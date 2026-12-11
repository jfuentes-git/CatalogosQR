using System.Data;
using CatalogosQR.Application.Cashier;
using CatalogosQR.Application.Common;
using CatalogosQR.Application.Customers;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Orders;
using CatalogosQR.Domain.Commerce;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Cashier;

public sealed class CashierService(
    CatalogosQrDbContext db,
    ITenantContext tenant,
    IEntitlementService entitlements,
    ICustomerService customers) : ICashierService
{
    private const string DefaultRegisterCode = "CAJA-1";
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<IReadOnlyList<CashierOrderSummary>> GetOrdersAsync(OrderPaymentStatus? paymentStatus, string? search, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        var query = db.Orders.AsNoTracking().Where(x => x.TenantId == TenantId);
        if (paymentStatus.HasValue)
        {
            query = query.Where(x => x.PaymentStatus == paymentStatus.Value);
            if (paymentStatus.Value == OrderPaymentStatus.Unpaid)
                query = query.Where(x => x.Status != OrderStatus.Rejected && x.Status != OrderStatus.Canceled);
        }
        else
        {
            query = query.Where(x => x.PaymentStatus == OrderPaymentStatus.Paid || (x.Status != OrderStatus.Rejected && x.Status != OrderStatus.Canceled));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.OrderNumber.Contains(term) ||
                x.CustomerName.Contains(term) ||
                x.CustomerPhone.Contains(term) ||
                (x.TableNumber != null && x.TableNumber.Contains(term)));
        }

        var orders = await query
            .OrderByDescending(x => x.PaidAtUtc ?? x.PlacedAtUtc)
            .Take(200)
            .ToListAsync(ct);

        return await MapOrdersAsync(orders, ct);
    }

    public async Task<CashierOrderSummary> RegisterPaymentAsync(Guid orderId, RegisterCashPaymentRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        var registerCode = NormalizeRegisterCode(request.RegisterCode);
        var tz = await ResolveBusinessTimeZoneAsync(ct);
        var todayLocal = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        // Regla POS: verificar si existe sesión abierta o si la caja ya fue cerrada hoy.
        var openSession = await db.CashRegisterCuts.SingleOrDefaultAsync(
            x => x.RegisterCode == registerCode && x.Status == CashRegisterCutStatus.Open, ct);

        if (openSession is not null)
        {
            if (openSession.ActiveCashierUserId.HasValue && tenant.UserId.HasValue && openSession.ActiveCashierUserId.Value != tenant.UserId.Value)
            {
                throw new BusinessRuleException(
                    $"La caja {registerCode} tiene una sesión activa a cargo de {openSession.ActiveCashierName ?? "otro cajero"}. Realiza la entrega de responsabilidad para continuar cobrando en esta sesión.");
            }
        }
        else
        {
            var hasClosedCutToday = await db.CashRegisterCuts.AnyAsync(
                x => x.RegisterCode == registerCode && x.CutDateLocal == todayLocal && x.Status == CashRegisterCutStatus.Closed, ct);
            if (hasClosedCutToday)
            {
                throw new BusinessRuleException(
                    $"La caja {registerCode} ya tiene un corte cerrado hoy. Pulsa «Abrir nueva sesión de caja» para registrar nuevos cobros.");
            }

            throw new BusinessRuleException(
                $"No hay una sesión de caja abierta en {registerCode}. Pulsa «Abrir sesión de caja» e ingresa el fondo inicial para registrar cobros.");
        }

        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct)
            ?? throw new KeyNotFoundException("Pedido no encontrado.");

        var canPay = order.Status is OrderStatus.PendingConfirmation
            or OrderStatus.Accepted
            or OrderStatus.Preparing
            or OrderStatus.Ready
            or OrderStatus.Delivered;

        if (!canPay)
        {
            throw new BusinessRuleException("No se pueden cobrar pedidos rechazados o cancelados.");
        }

        if (order.PaymentStatus == OrderPaymentStatus.Paid || await db.OrderCashPayments.AnyAsync(x => x.OrderId == orderId, ct))
            throw new BusinessRuleException("Este pedido ya fue cobrado.");

        var amountDue = decimal.Round(order.Subtotal, 2, MidpointRounding.AwayFromZero);
        decimal amountReceived;
        decimal changeGiven;

        if (request.Method == CashPaymentMethod.Cash)
        {
            amountReceived = decimal.Round(request.AmountReceived, 2, MidpointRounding.AwayFromZero);
            if (amountReceived < amountDue)
                throw new BusinessRuleException("El monto recibido en efectivo no puede ser menor al total del pedido.");
            changeGiven = decimal.Round(amountReceived - amountDue, 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            amountReceived = request.AmountReceived > 0
                ? decimal.Round(request.AmountReceived, 2, MidpointRounding.AwayFromZero)
                : amountDue;
            changeGiven = 0m;
        }

        var now = DateTime.UtcNow;
        var payment = new OrderCashPayment
        {
            TenantId = TenantId,
            OrderId = order.Id,
            Method = request.Method,
            AmountDue = amountDue,
            AmountReceived = amountReceived,
            ChangeGiven = changeGiven,
            Currency = order.Currency,
            Reference = Clean(request.Reference),
            PaidAtUtc = now,
            CashierUserId = tenant.UserId,
            CashRegisterCutId = openSession?.Id,
            Note = Clean(request.Note)
        };

        db.OrderCashPayments.Add(payment);
        order.PaymentStatus = OrderPaymentStatus.Paid;
        order.PaidAtUtc = now;
        order.UpdatedAtUtc = now;

        var customerId = await customers.EnsureCustomerForPaidOrderAsync(
            TenantId, order.CustomerName, order.CustomerPhone, order.DeliveryAddress, now, ct);
        if (customerId.HasValue)
            order.CustomerId = customerId;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (await MapOrdersAsync([order], ct))[0];
    }

    public async Task<DailyCashCutSummary> GetDailyCutAsync(DateOnly? date, string? registerCode, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        var normalizedRegister = NormalizeRegisterCode(registerCode);
        var tz = await ResolveBusinessTimeZoneAsync(ct);
        var targetLocalDate = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz));
        var localStart = targetLocalDate.ToDateTime(TimeOnly.MinValue);
        var localEnd = localStart.AddDays(1);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localStart, DateTimeKind.Unspecified), tz);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localEnd, DateTimeKind.Unspecified), tz);

        // Consolidado diario real: cada OrderCashPayment tiene OrderId único y pertenece a lo sumo a 1 corte -> 0 duplicados.
        var payments = await db.OrderCashPayments.AsNoTracking()
            .Where(x => x.PaidAtUtc >= startUtc && x.PaidAtUtc < endUtc)
            .ToListAsync(ct);

        var unpaidCount = await db.Orders.AsNoTracking()
            .CountAsync(x => x.PaymentStatus == OrderPaymentStatus.Unpaid
                && x.Status != OrderStatus.Rejected
                && x.Status != OrderStatus.Canceled, ct);

        var totalPaid = decimal.Round(payments.Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);
        var subtotalBase = decimal.Round(totalPaid / 1.16m, 2, MidpointRounding.AwayFromZero);
        var tax16 = decimal.Round(totalPaid - subtotalBase, 2, MidpointRounding.AwayFromZero);

        var cashPayments = payments.Where(x => x.Method == CashPaymentMethod.Cash).ToArray();
        var cashReceived = decimal.Round(cashPayments.Sum(x => x.AmountReceived), 2, MidpointRounding.AwayFromZero);
        var cashChange = decimal.Round(cashPayments.Sum(x => x.ChangeGiven), 2, MidpointRounding.AwayFromZero);
        var netCash = decimal.Round(cashPayments.Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);

        var breakdown = Enum.GetValues<CashPaymentMethod>()
            .Select(m =>
            {
                var matching = payments.Where(x => x.Method == m).ToArray();
                return new CashMethodBreakdown(m.ToString(), matching.Length, decimal.Round(matching.Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero));
            })
            .ToArray();

        var openSession = await db.CashRegisterCuts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RegisterCode == normalizedRegister && x.Status == CashRegisterCutStatus.Open, ct);

        var closedCuts = await db.CashRegisterCuts.AsNoTracking()
            .Where(x => x.RegisterCode == normalizedRegister && x.CutDateLocal == targetLocalDate && x.Status == CashRegisterCutStatus.Closed)
            .OrderByDescending(x => x.ClosedAtUtc)
            .ToListAsync(ct);

        var cutIdsForMovements = closedCuts.Select(x => x.Id).ToList();
        if (openSession is not null) cutIdsForMovements.Add(openSession.Id);

        var movementsByCut = cutIdsForMovements.Count == 0
            ? new Dictionary<Guid, List<CashRegisterMovement>>()
            : (await db.CashRegisterMovements.AsNoTracking()
                .Where(x => cutIdsForMovements.Contains(x.CashRegisterCutId))
                .OrderByDescending(x => x.OccurredAtUtc)
                .ToListAsync(ct))
                .GroupBy(x => x.CashRegisterCutId)
                .ToDictionary(g => g.Key, g => g.ToList());

        var closedSummaries = closedCuts.Select(c =>
        {
            var cutMovs = movementsByCut.GetValueOrDefault(c.Id);
            return ToCutSummary(c, cutMovs?.Select(ToMovementSummary).ToArray());
        }).ToArray();
        var latestClosedCut = closedSummaries.FirstOrDefault();
        var isRegisterClosed = openSession is null && latestClosedCut is not null;

        // Totales de la sesión en curso (solo pagos que aún no pertenecen a un corte cerrado).
        var currentSessionPayments = openSession is not null
            ? payments.Where(p => p.CashRegisterCutId == openSession.Id).ToArray()
            : isRegisterClosed
                ? []
                : payments.Where(p => p.CashRegisterCutId == null).ToArray();

        var sessionOrdersCount = currentSessionPayments.Length;
        var sessionTotalPaid = decimal.Round(currentSessionPayments.Sum(p => p.AmountDue), 2, MidpointRounding.AwayFromZero);
        var sessionNetCash = decimal.Round(currentSessionPayments.Where(p => p.Method == CashPaymentMethod.Cash).Sum(p => p.AmountDue), 2, MidpointRounding.AwayFromZero);

        var openMovements = openSession is not null ? (movementsByCut.GetValueOrDefault(openSession.Id) ?? []) : [];
        var sessionCashIn = decimal.Round(openMovements.Where(m => m.MovementType == CashRegisterMovementType.CashIn).Sum(m => m.Amount), 2, MidpointRounding.AwayFromZero);
        var sessionCashOut = decimal.Round(openMovements.Where(m => m.MovementType == CashRegisterMovementType.CashOut).Sum(m => m.Amount), 2, MidpointRounding.AwayFromZero);
        var openMovementSummaries = openMovements.Select(ToMovementSummary).ToArray();

        return new DailyCashCutSummary(
            startUtc,
            payments.Count,
            unpaidCount,
            totalPaid,
            subtotalBase,
            tax16,
            cashReceived,
            cashChange,
            netCash,
            breakdown,
            normalizedRegister,
            isRegisterClosed,
            openSession is null ? null : ToCutSummary(openSession, openMovementSummaries, sessionCashIn, sessionCashOut),
            latestClosedCut,
            closedSummaries,
            sessionOrdersCount,
            sessionTotalPaid,
            sessionNetCash,
            sessionCashIn,
            sessionCashOut,
            openMovementSummaries);
    }

    public async Task<CashRegisterCutSummary> OpenSessionAsync(OpenCashSessionRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        var registerCode = NormalizeRegisterCode(request.RegisterCode);
        var tz = await ResolveBusinessTimeZoneAsync(ct);
        var nowUtc = DateTime.UtcNow;
        var todayLocal = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var existingOpen = await db.CashRegisterCuts.SingleOrDefaultAsync(
            x => x.RegisterCode == registerCode && x.Status == CashRegisterCutStatus.Open, ct);

        if (existingOpen is not null)
        {
            if (existingOpen.ActiveCashierUserId.HasValue && tenant.UserId.HasValue && existingOpen.ActiveCashierUserId.Value != tenant.UserId.Value)
            {
                throw new BusinessRuleException(
                    $"Ya existe una sesión activa en {registerCode} a cargo de {existingOpen.ActiveCashierName ?? "otro cajero"}. Utiliza la entrega de responsabilidad para continuar la sesión.");
            }
            throw new BusinessRuleException($"Ya existe una sesión de caja abierta en {registerCode} ({existingOpen.CutNumber}).");
        }

        var latestClosed = await db.CashRegisterCuts.AsNoTracking()
            .Where(x => x.RegisterCode == registerCode && x.CutDateLocal == todayLocal && x.Status == CashRegisterCutStatus.Closed)
            .OrderByDescending(x => x.ClosedAtUtc)
            .FirstOrDefaultAsync(ct);

        var countToday = await db.CashRegisterCuts.CountAsync(
            x => x.RegisterCode == registerCode && x.CutDateLocal == todayLocal, ct);

        var cutNumber = $"{registerCode}-{todayLocal:yyyyMMdd}-{(countToday + 1):00}";
        var actorName = await ResolveCurrentUserNameAsync(ct);
        var currency = await ResolveBusinessCurrencyAsync(ct);

        var session = new CashRegisterCut
        {
            TenantId = TenantId,
            RegisterCode = registerCode,
            CutNumber = cutNumber,
            CutDateLocal = todayLocal,
            Status = CashRegisterCutStatus.Open,
            PreviousCutId = latestClosed?.Id,
            OpenedAtUtc = nowUtc,
            OpenedByUserId = tenant.UserId,
            OpenedByName = actorName,
            ActiveCashierUserId = tenant.UserId,
            ActiveCashierName = actorName,
            InitialFloat = decimal.Round(Math.Max(0m, request.InitialFloat), 2, MidpointRounding.AwayFromZero),
            Currency = currency,
            Note = Clean(request.Note)
        };

        db.CashRegisterCuts.Add(session);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToCutSummary(session);
    }

    public async Task<CashRegisterCutSummary> HandoverSessionAsync(Guid sessionId, HandoverCashSessionRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var session = await db.CashRegisterCuts.SingleOrDefaultAsync(x => x.Id == sessionId, ct)
            ?? throw new KeyNotFoundException("Sesión de caja no encontrada.");

        if (session.Status != CashRegisterCutStatus.Open)
            throw new BusinessRuleException("Solo se puede entregar la responsabilidad de una sesión de caja abierta.");

        var actorName = await ResolveCurrentUserNameAsync(ct);
        var nowUtc = DateTime.UtcNow;

        var sessionCashTotal = await db.OrderCashPayments.AsNoTracking()
            .Where(x => x.CashRegisterCutId == session.Id && x.Method == CashPaymentMethod.Cash)
            .SumAsync(x => (decimal?)x.AmountDue, ct) ?? 0m;
        var sessionMovements = await db.CashRegisterMovements.AsNoTracking()
            .Where(x => x.CashRegisterCutId == session.Id)
            .OrderByDescending(x => x.OccurredAtUtc)
            .ToListAsync(ct);
        var sessionCashIn = decimal.Round(sessionMovements.Where(x => x.MovementType == CashRegisterMovementType.CashIn).Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero);
        var sessionCashOut = decimal.Round(sessionMovements.Where(x => x.MovementType == CashRegisterMovementType.CashOut).Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero);
        var expectedAtHandover = decimal.Round(session.InitialFloat + sessionCashTotal + sessionCashIn - sessionCashOut, 2, MidpointRounding.AwayFromZero);

        session.HandoverFromName = session.ActiveCashierName;
        session.HandoverAtUtc = nowUtc;
        session.HandoverNote = Clean(request.Note) ?? "Entrega de responsabilidad de turno en caja.";
        session.HandoverExpectedCash = expectedAtHandover;
        if (request.CountedCash.HasValue)
        {
            var counted = decimal.Round(Math.Max(0m, request.CountedCash.Value), 2, MidpointRounding.AwayFromZero);
            session.HandoverCountedCash = counted;
            session.HandoverCashDifference = decimal.Round(counted - expectedAtHandover, 2, MidpointRounding.AwayFromZero);
        }
        session.ActiveCashierUserId = tenant.UserId;
        session.ActiveCashierName = actorName;
        session.UpdatedAtUtc = nowUtc;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToCutSummary(session, sessionMovements.Select(ToMovementSummary).ToArray(), sessionCashIn, sessionCashOut);
    }

    public async Task<CashRegisterMovementSummary> RegisterMovementAsync(Guid sessionId, RegisterCashMovementRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);
        var amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0m)
            throw new BusinessRuleException("El monto del movimiento debe ser mayor a cero.");

        var reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessRuleException("Debes indicar el motivo del movimiento.");

        var note = Clean(request.Note);
        if (reason.Equals("Otro", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(note))
            throw new BusinessRuleException("Cuando el motivo es 'Otro', debes escribir una nota descriptiva.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var session = await db.CashRegisterCuts.SingleOrDefaultAsync(x => x.Id == sessionId, ct)
            ?? throw new KeyNotFoundException("Sesión de caja no encontrada.");

        if (session.Status != CashRegisterCutStatus.Open)
            throw new BusinessRuleException("Solo puedes registrar movimientos en una sesión de caja abierta.");

        if (session.ActiveCashierUserId.HasValue && tenant.UserId.HasValue && session.ActiveCashierUserId.Value != tenant.UserId.Value && !tenant.CanManageCatalogDesign)
            throw new BusinessRuleException($"La sesión activa de {session.RegisterCode} está a cargo de {session.ActiveCashierName ?? "otro cajero"}.");

        if (request.MovementType == CashRegisterMovementType.CashOut)
        {
            var cashPayments = await db.OrderCashPayments.AsNoTracking()
                .Where(x => x.CashRegisterCutId == session.Id && x.Method == CashPaymentMethod.Cash)
                .SumAsync(x => (decimal?)x.AmountDue, ct) ?? 0m;
            var existingMovements = await db.CashRegisterMovements.AsNoTracking()
                .Where(x => x.CashRegisterCutId == session.Id)
                .ToListAsync(ct);
            var cashIn = existingMovements.Where(x => x.MovementType == CashRegisterMovementType.CashIn).Sum(x => x.Amount);
            var cashOut = existingMovements.Where(x => x.MovementType == CashRegisterMovementType.CashOut).Sum(x => x.Amount);
            var available = decimal.Round(session.InitialFloat + cashPayments + cashIn - cashOut, 2, MidpointRounding.AwayFromZero);
            if (amount > available)
                throw new BusinessRuleException($"Saldo insuficiente en gaveta para realizar este retiro. Disponible actual: ${available:0.00}.");
        }

        var nowUtc = DateTime.UtcNow;
        var actorName = await ResolveCurrentUserNameAsync(ct);
        var movement = new CashRegisterMovement
        {
            TenantId = TenantId,
            CashRegisterCutId = session.Id,
            RegisterCode = session.RegisterCode,
            MovementType = request.MovementType,
            Amount = amount,
            Reason = reason,
            Note = note,
            Currency = session.Currency,
            OccurredAtUtc = nowUtc,
            ActorUserId = tenant.UserId,
            ActorName = actorName
        };

        db.CashRegisterMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToMovementSummary(movement);
    }

    public async Task<CashRegisterCutSummary> CloseDailyCutAsync(CloseCashCutRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);

        var registerCode = NormalizeRegisterCode(request.RegisterCode);
        var tz = await ResolveBusinessTimeZoneAsync(ct);
        var nowUtc = DateTime.UtcNow;
        var targetLocalDate = request.Date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz));
        var localStart = targetLocalDate.ToDateTime(TimeOnly.MinValue);
        var localEnd = localStart.AddDays(1);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localStart, DateTimeKind.Unspecified), tz);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localEnd, DateTimeKind.Unspecified), tz);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var openSession = await db.CashRegisterCuts.SingleOrDefaultAsync(
            x => x.RegisterCode == registerCode && x.Status == CashRegisterCutStatus.Open, ct);

        if (openSession is not null && openSession.ActiveCashierUserId.HasValue && tenant.UserId.HasValue && openSession.ActiveCashierUserId.Value != tenant.UserId.Value)
        {
            throw new BusinessRuleException(
                $"La sesión activa en {registerCode} pertenece a {openSession.ActiveCashierName ?? "otro cajero"}. Realiza la entrega de responsabilidad antes de cerrar el corte.");
        }

        if (openSession is null)
        {
            var alreadyClosed = await db.CashRegisterCuts.AnyAsync(
                x => x.RegisterCode == registerCode && x.CutDateLocal == targetLocalDate && x.Status == CashRegisterCutStatus.Closed, ct);
            if (alreadyClosed)
            {
                throw new BusinessRuleException(
                    $"La caja {registerCode} ya se encuentra cerrada para esta fecha. Abre una nueva sesión de caja para registrar nuevos cobros y generar otro corte.");
            }
        }

        // Solo pagos de ESTA sesión (si es sesión abierta, sus pagos; si es primer corte implícito, pagos sin CashRegisterCutId de esa fecha).
        var sessionPayments = openSession is not null
            ? await db.OrderCashPayments.Where(x => x.CashRegisterCutId == openSession.Id).ToListAsync(ct)
            : await db.OrderCashPayments.Where(x => x.CashRegisterCutId == null && x.PaidAtUtc >= startUtc && x.PaidAtUtc < endUtc).ToListAsync(ct);

        var totalPaid = decimal.Round(sessionPayments.Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);
        var subtotalBase = decimal.Round(totalPaid / 1.16m, 2, MidpointRounding.AwayFromZero);
        var tax16 = decimal.Round(totalPaid - subtotalBase, 2, MidpointRounding.AwayFromZero);

        var cashTotal = decimal.Round(sessionPayments.Where(x => x.Method == CashPaymentMethod.Cash).Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);
        var cardTotal = decimal.Round(sessionPayments.Where(x => x.Method == CashPaymentMethod.CardTerminal).Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);
        var transferTotal = decimal.Round(sessionPayments.Where(x => x.Method == CashPaymentMethod.BankTransfer).Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);
        var otherTotal = decimal.Round(sessionPayments.Where(x => x.Method == CashPaymentMethod.Other).Sum(x => x.AmountDue), 2, MidpointRounding.AwayFromZero);

        var initialFloat = openSession is not null && request.InitialFloat <= 0
            ? openSession.InitialFloat
            : decimal.Round(Math.Max(0m, request.InitialFloat), 2, MidpointRounding.AwayFromZero);

        var sessionMovements = openSession is not null
            ? await db.CashRegisterMovements.AsNoTracking()
                .Where(x => x.CashRegisterCutId == openSession.Id)
                .OrderByDescending(x => x.OccurredAtUtc)
                .ToListAsync(ct)
            : [];
        var cashInTotal = decimal.Round(sessionMovements.Where(x => x.MovementType == CashRegisterMovementType.CashIn).Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero);
        var cashOutTotal = decimal.Round(sessionMovements.Where(x => x.MovementType == CashRegisterMovementType.CashOut).Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero);

        var expectedCash = decimal.Round(initialFloat + cashTotal + cashInTotal - cashOutTotal, 2, MidpointRounding.AwayFromZero);
        var countedCash = decimal.Round(Math.Max(0m, request.CountedCash), 2, MidpointRounding.AwayFromZero);
        var difference = decimal.Round(countedCash - expectedCash, 2, MidpointRounding.AwayFromZero);
        var actorName = await ResolveCurrentUserNameAsync(ct);

        CashRegisterCut targetCut;
        if (openSession is not null)
        {
            targetCut = openSession;
            targetCut.Status = CashRegisterCutStatus.Closed;
            targetCut.InitialFloat = initialFloat;
            targetCut.CashInTotal = cashInTotal;
            targetCut.CashOutTotal = cashOutTotal;
            targetCut.PaidOrdersCount = sessionPayments.Count;
            targetCut.TotalPaidAmount = totalPaid;
            targetCut.SubtotalWithoutTax = subtotalBase;
            targetCut.Tax16Included = tax16;
            targetCut.CashTotal = cashTotal;
            targetCut.CardTotal = cardTotal;
            targetCut.TransferTotal = transferTotal;
            targetCut.OtherTotal = otherTotal;
            targetCut.ExpectedCash = expectedCash;
            targetCut.CountedCash = countedCash;
            targetCut.CashDifference = difference;
            targetCut.ClosedAtUtc = nowUtc;
            targetCut.ClosedByUserId = tenant.UserId;
            targetCut.ClosedByName = actorName;
            targetCut.Note = Clean(request.Note) ?? targetCut.Note;
            targetCut.UpdatedAtUtc = nowUtc;
        }
        else
        {
            var countToday = await db.CashRegisterCuts.CountAsync(
                x => x.RegisterCode == registerCode && x.CutDateLocal == targetLocalDate, ct);
            var cutNumber = $"{registerCode}-{targetLocalDate:yyyyMMdd}-{(countToday + 1):00}";
            var currency = await ResolveBusinessCurrencyAsync(ct);

            targetCut = new CashRegisterCut
            {
                TenantId = TenantId,
                RegisterCode = registerCode,
                CutNumber = cutNumber,
                CutDateLocal = targetLocalDate,
                Status = CashRegisterCutStatus.Closed,
                OpenedAtUtc = startUtc,
                OpenedByUserId = tenant.UserId,
                OpenedByName = actorName,
                ActiveCashierUserId = tenant.UserId,
                ActiveCashierName = actorName,
                PaidOrdersCount = sessionPayments.Count,
                TotalPaidAmount = totalPaid,
                SubtotalWithoutTax = subtotalBase,
                Tax16Included = tax16,
                CashTotal = cashTotal,
                CardTotal = cardTotal,
                TransferTotal = transferTotal,
                OtherTotal = otherTotal,
                InitialFloat = initialFloat,
                CashInTotal = cashInTotal,
                CashOutTotal = cashOutTotal,
                ExpectedCash = expectedCash,
                CountedCash = countedCash,
                CashDifference = difference,
                Currency = currency,
                ClosedAtUtc = nowUtc,
                ClosedByUserId = tenant.UserId,
                ClosedByName = actorName,
                Note = Clean(request.Note)
            };

            db.CashRegisterCuts.Add(targetCut);
            await db.SaveChangesAsync(ct);

            // Vincular inmutablemente los pagos de la primera sesión a este corte para garantizar 0 duplicidad.
            foreach (var p in sessionPayments)
            {
                p.CashRegisterCutId = targetCut.Id;
                p.UpdatedAtUtc = nowUtc;
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToCutSummary(targetCut, sessionMovements.Select(ToMovementSummary).ToArray());
    }

    public async Task<IReadOnlyList<CashRegisterCutSummary>> GetCutHistoryAsync(DateOnly? date, string? registerCode, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);
        var query = db.CashRegisterCuts.AsNoTracking()
            .Where(x => x.Status == CashRegisterCutStatus.Closed);

        if (date.HasValue)
            query = query.Where(x => x.CutDateLocal == date.Value);
        if (!string.IsNullOrWhiteSpace(registerCode))
        {
            var normalized = NormalizeRegisterCode(registerCode);
            query = query.Where(x => x.RegisterCode == normalized);
        }

        var items = await query
            .OrderByDescending(x => x.ClosedAtUtc)
            .Take(50)
            .ToListAsync(ct);

        var cutIds = items.Select(x => x.Id).ToArray();
        var movementsByCut = cutIds.Length == 0
            ? new Dictionary<Guid, CashRegisterMovementSummary[]>()
            : (await db.CashRegisterMovements.AsNoTracking()
                .Where(m => cutIds.Contains(m.CashRegisterCutId))
                .OrderByDescending(m => m.OccurredAtUtc)
                .ToListAsync(ct))
                .GroupBy(m => m.CashRegisterCutId)
                .ToDictionary(g => g.Key, g => g.Select(ToMovementSummary).ToArray());

        return items.Select(x => ToCutSummary(x, movementsByCut.GetValueOrDefault(x.Id))).ToArray();
    }

    public async Task<CashRegistersOverview> GetRegistersOverviewAsync(CancellationToken ct)
    {
        await EnsureCashierAsync(ct);
        await EnsureDefaultRegisterAsync(ct);

        var (planName, limit) = await ResolveCashRegisterPlanInfoAsync(ct);
        var registers = await db.CashRegisters.AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.CreatedAtUtc)
            .ToListAsync(ct);

        var openSessions = await db.CashRegisterCuts.AsNoTracking()
            .Where(x => x.Status == CashRegisterCutStatus.Open)
            .ToDictionaryAsync(x => x.RegisterCode, StringComparer.OrdinalIgnoreCase, ct);

        var activeCount = registers.Count(x => x.IsActive);
        var available = limit < 0 ? 999 : Math.Max(0, limit - activeCount);

        var summaries = registers.Select(r =>
        {
            openSessions.TryGetValue(r.Code, out var open);
            return new CashRegisterSummary(r.Id, r.Code, r.Name, r.IsActive, r.SortOrder, open is not null, open?.ActiveCashierName);
        }).ToArray();

        return new CashRegistersOverview(planName, limit, activeCount, available, summaries);
    }

    public async Task<CashRegisterSummary> CreateRegisterAsync(CreateCashRegisterRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);
        if (!tenant.IsTenantOwner && !tenant.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Solo el propietario del negocio puede administrar las cajas.");

        var name = Clean(request.Name) ?? throw new BusinessRuleException("El nombre de la caja es obligatorio.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await EnsureDefaultRegisterInTxAsync(ct);

        var (planName, limit) = await ResolveCashRegisterPlanInfoAsync(ct);
        var existing = await db.CashRegisters.OrderBy(x => x.SortOrder).ToListAsync(ct);
        var activeCount = existing.Count(x => x.IsActive);

        if (limit >= 0 && activeCount >= limit)
            throw new BusinessRuleException($"Tu plan {planName} permite un máximo de {limit} caja(s) activa(s). Mejora a Premium para habilitar hasta 10 cajas.");

        if (existing.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new BusinessRuleException($"Ya existe una caja llamada '{name}'.");

        var nextIndex = existing.Count + 1;
        var code = $"CAJA-{nextIndex}";
        while (existing.Any(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase)))
        {
            nextIndex++;
            code = $"CAJA-{nextIndex}";
        }

        var register = new CashRegister
        {
            TenantId = TenantId,
            Code = code,
            Name = name,
            IsActive = true,
            SortOrder = nextIndex
        };

        db.CashRegisters.Add(register);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new CashRegisterSummary(register.Id, register.Code, register.Name, register.IsActive, register.SortOrder, false, null);
    }

    public async Task<CashRegisterSummary> UpdateRegisterAsync(Guid registerId, UpdateCashRegisterRequest request, CancellationToken ct)
    {
        await EnsureCashierAsync(ct);
        if (!tenant.IsTenantOwner && !tenant.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Solo el propietario del negocio puede administrar las cajas.");

        var name = Clean(request.Name) ?? throw new BusinessRuleException("El nombre de la caja es obligatorio.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var register = await db.CashRegisters.SingleOrDefaultAsync(x => x.Id == registerId, ct)
            ?? throw new KeyNotFoundException("Caja no encontrada.");

        var duplicateName = await db.CashRegisters.AnyAsync(x => x.Id != registerId && x.Name.ToLower() == name.ToLower(), ct);
        if (duplicateName)
            throw new BusinessRuleException($"Ya existe otra caja llamada '{name}'.");

        var openSession = await db.CashRegisterCuts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.RegisterCode == register.Code && x.Status == CashRegisterCutStatus.Open, ct);

        if (!request.IsActive && register.IsActive)
        {
            if (openSession is not null)
                throw new BusinessRuleException($"No se puede desactivar '{register.Name}' porque tiene una sesión abierta ({openSession.CutNumber}). Cierra el corte primero.");

            var activeCount = await db.CashRegisters.CountAsync(x => x.IsActive, ct);
            if (activeCount <= 1)
                throw new BusinessRuleException("Debe existir al menos una caja activa en el negocio.");
        }
        else if (request.IsActive && !register.IsActive)
        {
            var (planName, limit) = await ResolveCashRegisterPlanInfoAsync(ct);
            var activeCount = await db.CashRegisters.CountAsync(x => x.IsActive, ct);
            if (limit >= 0 && activeCount >= limit)
                throw new BusinessRuleException($"Tu plan {planName} permite un máximo de {limit} caja(s) activa(s). Desactiva otra caja o mejora tu plan.");
        }

        register.Name = name;
        register.IsActive = request.IsActive;
        register.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new CashRegisterSummary(register.Id, register.Code, register.Name, register.IsActive, register.SortOrder, openSession is not null, openSession?.ActiveCashierName);
    }

    private async Task EnsureDefaultRegisterAsync(CancellationToken ct)
    {
        if (await db.CashRegisters.AnyAsync(ct)) return;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await EnsureDefaultRegisterInTxAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task EnsureDefaultRegisterInTxAsync(CancellationToken ct)
    {
        if (await db.CashRegisters.AnyAsync(ct)) return;
        db.CashRegisters.Add(new CashRegister
        {
            TenantId = TenantId,
            Code = DefaultRegisterCode,
            Name = "Caja Principal",
            IsActive = true,
            SortOrder = 1
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<(string PlanName, int Limit)> ResolveCashRegisterPlanInfoAsync(CancellationToken ct)
    {
        var limit = await entitlements.GetLimitAsync("cash_registers.max", ct);
        var planName = await db.Subscriptions.AsNoTracking()
            .Where(x => x.Status == CatalogosQR.Domain.Shared.SubscriptionStatus.Active && x.PlanCode != "FREE")
            .OrderByDescending(x => x.StartedAtUtc)
            .Join(db.SubscriptionPlans.AsNoTracking(), s => s.SubscriptionPlanId, p => p.Id, (s, p) => p.Name)
            .FirstOrDefaultAsync(ct) ?? "Actual";
        return (planName, limit);
    }

    private async Task<string?> ResolveCurrentUserNameAsync(CancellationToken ct)
    {
        if (!tenant.UserId.HasValue) return null;
        return await db.Users.AsNoTracking()
            .Where(u => u.Id == tenant.UserId.Value)
            .Select(u => string.IsNullOrWhiteSpace(u.DisplayName) ? u.Email : u.DisplayName)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<string> ResolveBusinessCurrencyAsync(CancellationToken ct) =>
        await db.Businesses.AsNoTracking()
            .Where(x => x.TenantId == TenantId)
            .Select(x => x.DefaultCurrency)
            .FirstOrDefaultAsync(ct) ?? "MXN";

    private static CashRegisterMovementSummary ToMovementSummary(CashRegisterMovement m) => new(
        m.Id, m.CashRegisterCutId, m.RegisterCode, m.MovementType.ToString(), m.Amount, m.Reason, m.Note, m.Currency, m.OccurredAtUtc, m.ActorName);

    private CashRegisterCutSummary ToCutSummary(CashRegisterCut x, IReadOnlyList<CashRegisterMovementSummary>? movements = null, decimal? overrideCashIn = null, decimal? overrideCashOut = null) => new(
        x.Id, x.RegisterCode, x.CutNumber, x.CutDateLocal, x.Status.ToString(), x.PreviousCutId,
        x.OpenedAtUtc, x.OpenedByName, x.ActiveCashierUserId, x.ActiveCashierName,
        !x.ActiveCashierUserId.HasValue || (tenant.UserId.HasValue && x.ActiveCashierUserId.Value == tenant.UserId.Value),
        x.HandoverAtUtc, x.HandoverFromName, x.HandoverNote,
        x.PaidOrdersCount, x.TotalPaidAmount, x.SubtotalWithoutTax, x.Tax16Included,
        x.CashTotal, x.CardTotal, x.TransferTotal, x.OtherTotal,
        x.InitialFloat, x.ExpectedCash, x.CountedCash, x.CashDifference,
        x.Currency, x.ClosedAtUtc, x.ClosedByName, x.Note,
        x.HandoverExpectedCash, x.HandoverCountedCash, x.HandoverCashDifference,
        overrideCashIn ?? x.CashInTotal,
        overrideCashOut ?? x.CashOutTotal,
        movements);

    private async Task<TimeZoneInfo> ResolveBusinessTimeZoneAsync(CancellationToken ct)
    {
        var tzId = await db.Businesses.AsNoTracking()
            .Where(x => x.TenantId == TenantId)
            .Select(x => x.TimeZoneId)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(tzId)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(tzId); }
        catch { return TimeZoneInfo.Utc; }
    }

    private async Task<IReadOnlyList<CashierOrderSummary>> MapOrdersAsync(IReadOnlyList<Order> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return [];
        var ids = orders.Select(x => x.Id).ToArray();
        var lines = await db.OrderItems.AsNoTracking().Where(x => ids.Contains(x.OrderId)).ToListAsync(ct);
        var payments = await db.OrderCashPayments.AsNoTracking().Where(x => ids.Contains(x.OrderId)).ToListAsync(ct);
        var paymentByOrder = payments.ToDictionary(x => x.OrderId);

        return orders.Select(order =>
        {
            paymentByOrder.TryGetValue(order.Id, out var pay);
            var paySummary = pay is null ? null : new CashPaymentSummary(
                pay.Id, pay.OrderId, pay.Method.ToString(), pay.AmountDue, pay.AmountReceived,
                pay.ChangeGiven, pay.Currency, pay.Reference, pay.PaidAtUtc, pay.CashierUserId, pay.Note);
            var itemSummaries = lines.Where(x => x.OrderId == order.Id)
                .Select(x => new OrderItemSummary(x.ProductId ?? Guid.Empty, x.ProductNameSnapshot, x.SkuSnapshot, x.Quantity, x.UnitPrice, x.LineTotal, x.CustomerNote))
                .ToArray();

            var hasReservedStock = order.StockReservedAtUtc.HasValue && !order.StockDeductedAtUtc.HasValue && !order.StockReturnedAtUtc.HasValue && order.Status != OrderStatus.Delivered && order.Status != OrderStatus.Canceled;
            return new CashierOrderSummary(
                order.Id, order.OrderNumber, order.Status.ToString(), order.PaymentStatus.ToString(),
                order.CustomerName, order.CustomerPhone, order.FulfillmentType.ToString(),
                order.DeliveryAddress, order.TableNumber, order.Notes, order.Currency,
                order.Subtotal, order.PlacedAtUtc, order.PaidAtUtc, paySummary, itemSummaries, order.DeliveryFee, hasReservedStock);
        }).ToArray();
    }

    private async Task EnsureCashierAsync(CancellationToken ct)
    {
        if (tenant.TenantId is null || tenant.UserId is null)
            throw new UnauthorizedAccessException("Se requiere una membresía activa de negocio.");
        if (!await entitlements.HasActiveModuleAsync(TenantId, "CASHIER", ct))
            throw new UnauthorizedAccessException("El módulo de Caja no está activo para este negocio.");
    }

    private static string NormalizeRegisterCode(string? registerCode)
    {
        var cleaned = string.IsNullOrWhiteSpace(registerCode) ? DefaultRegisterCode : registerCode.Trim().ToUpperInvariant();
        return cleaned.Length > 40 ? cleaned[..40] : cleaned;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
