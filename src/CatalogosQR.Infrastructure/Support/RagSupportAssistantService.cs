using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CatalogosQR.Application.Subscriptions;
using CatalogosQR.Application.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogosQR.Infrastructure.Support;

public sealed partial class RagSupportAssistantService(
    IChatClient chatClient,
    IPublicPlanQueryService publicPlans,
    IOptions<SupportAiOptions> options,
    ILogger<RagSupportAssistantService> logger) : ISupportAssistantService
{
    private sealed record DocMeta(string FileName, string ArticleId, string ModuleLabel, string Audience, string? RequiredModule, string? Route);
    private sealed record DocChunk(DocMeta Meta, string SectionTitle, string Content, string NormalizedText);

    private static readonly DocMeta[] ManualCatalog =
    [
        new("01-cuenta-y-acceso.md", "cuenta-y-acceso", "Cuenta y acceso", "all", null, "/app/profile"),
        new("02-catalogos-y-productos.md", "catalogos-y-productos", "Catálogos", "module", "CATALOGS", "/app/catalogs"),
        new("03-pedidos-y-catalogo-publico.md", "pedidos-y-catalogo-publico", "Pedidos", "module", "ORDERS", "/app/orders"),
        new("04-inventario.md", "inventario", "Inventario", "module", "INVENTORY", "/app/inventory"),
        new("05-caja-y-tickets.md", "caja-y-tickets", "Caja", "module", "CASHIER", "/app/cashier"),
        new("06-dashboard-bi.md", "dashboard-bi", "Dashboard BI", "module", "DASHBOARD", "/app/dashboard"),
        new("07-equipo-y-roles.md", "equipo-y-roles", "Equipo y roles", "owner", null, "/app/team"),
        new("08-planes-pagos-y-gracia.md", "planes-pagos-y-gracia", "Suscripción y pagos", "owner", null, "/app/subscription"),
        new("09-datos-del-negocio-y-expansiones.md", "datos-del-negocio-y-expansiones", "Configuración del Negocio", "owner", null, "/app/business"),
        new("10-clientes.md", "clientes", "Clientes", "module", "CUSTOMERS", "/app/customers"),
        new("11-superadministrador.md", "administracion-plataforma", "Administración de plataforma", "admin", null, "/admin/subscriptions")
    ];

    private static readonly HashSet<string> Stopwords = new(StringComparer.Ordinal)
    {
        "a", "al", "algo", "ante", "como", "con", "cual", "cuales", "cuando", "de", "del", "desde",
        "donde", "el", "ella", "en", "entre", "es", "esa", "ese", "eso", "esta", "este", "esto",
        "fue", "ha", "hacer", "hago", "hay", "la", "las", "le", "les", "lo", "los", "me", "mi", "mis",
        "no", "nos", "o", "para", "pero", "por", "porque", "puedo", "que", "quien", "se", "si", "sin",
        "sobre", "su", "sus", "te", "tengo", "tu", "un", "una", "uno", "unos", "unas", "y", "ya", "yo"
    };

    private static readonly object CacheLock = new();
    private static IReadOnlyList<DocChunk>? CachedChunks;

    public async Task<SupportAssistantResponse> AskAsync(
        string question,
        IReadOnlyList<string> allowedModuleCodes,
        bool isOwner,
        CancellationToken ct,
        bool isPlatformAdmin = false)
    {
        var trimmed = (question ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return new SupportAssistantResponse(
                "Escribe tu duda para buscarla en las guías disponibles para tu perfil.",
                false,
                false,
                []);
        }

        var allowedSet = new HashSet<string>(allowedModuleCodes, StringComparer.OrdinalIgnoreCase);
        var chunks = GetOrLoadChunks()
            .Where(c => IsChunkVisible(c.Meta, allowedSet, isOwner, isPlatformAdmin))
            .ToList();

        var ranked = RetrieveTopChunks(chunks, trimmed, topK: 5);
        if (ranked.Count == 0)
        {
            return new SupportAssistantResponse(
                $"No encontré información sobre «{trimmed}» en la documentación habilitada para tu perfil. Te recomiendo escalar tu consulta directamente con un especialista de soporte técnico por WhatsApp.",
                false,
                true,
                []);
        }

        var citations = ranked
            .GroupBy(r => r.Meta.ArticleId)
            .Select(g =>
            {
                var first = g.First();
                return new SupportCitation(first.Meta.ArticleId, first.Meta.ModuleLabel, first.SectionTitle, first.Meta.Route);
            })
            .ToArray();

        var contextBuilder = new StringBuilder();
        var livePlanContext = await BuildRoleScopedPlanContextAsync(allowedSet, isOwner, ct);
        if (!string.IsNullOrWhiteSpace(livePlanContext))
        {
            contextBuilder.AppendLine("--- CAPACIDADES Y LÍMITES VIGENTES (PREVALECEN SOBRE CUALQUIER CIFRA ESTÁTICA) ---");
            contextBuilder.AppendLine(livePlanContext);
            contextBuilder.AppendLine();
        }

        for (var i = 0; i < ranked.Count; i++)
        {
            var chunk = ranked[i];
            contextBuilder.AppendLine($"--- FRAGMENTO {i + 1} [{chunk.Meta.ModuleLabel} · {chunk.SectionTitle}] ---");
            contextBuilder.AppendLine(chunk.Content);
            contextBuilder.AppendLine();
        }

        var systemPrompt = """
            Eres el asistente de soporte oficial de CatálogosQR.
            Reglas estrictas:
            1. Responde únicamente en español claro, amable y conciso, usando EXCLUSIVAMENTE los fragmentos de documentación proporcionados.
            2. Usa siempre nombres de menú amigables para el usuario (por ejemplo: «Menú → Pedidos», «Menú → Catálogos», «Menú → Caja»). Nunca muestres rutas técnicas, nombres de tablas, bases de datos ni códigos internos.
            3. No inventes funciones, precios ni menciones módulos, precios o límites de usuarios que no aparezcan en los fragmentos autorizados para este usuario.
            4. Si se incluye el bloque «CAPACIDADES Y LÍMITES VIGENTES», sus cifras aplican únicamente a las cuotas totales y precios de cada plan (catálogos, categorías, productos totales, usuarios, clientes o cajas) y prevalecen sobre cifras distintas de cuotas de plan en los fragmentos; NO las confundas con reglas de interfaz o pantalla (como paginación de tablas por página, fotos por producto o validaciones operativas).
            5. Si los fragmentos NO responden con certeza la pregunta del usuario, indícalo con honestidad, ofrece lo más cercano si aplica, y agrega exactamente la etiqueta [ESCALATE] al final de tu respuesta para ofrecer soporte humano por WhatsApp.
            6. Usa listas cortas cuando expliques pasos.
            """;

        var userMessage = $"""
            Pregunta del usuario:
            {trimmed}

            Fragmentos oficiales autorizados para su rol:
            {contextBuilder}
            """;

        try
        {
            var completion = await chatClient.CompleteAsync(
                new ChatCompletionRequest(
                    systemPrompt,
                    [new ChatMessageItem("user", userMessage)],
                    MaxOutputTokens: 450,
                    Temperature: 0.15),
                ct);

            var rawAnswer = completion.Content;
            var suggestEscalation = rawAnswer.Contains("[ESCALATE]", StringComparison.OrdinalIgnoreCase);
            var cleanAnswer = rawAnswer.Replace("[ESCALATE]", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();

            return new SupportAssistantResponse(
                cleanAnswer,
                ResolvedFromDocs: !suggestEscalation,
                SuggestHumanEscalation: suggestEscalation,
                Citations: citations);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Fallo en IChatClient durante consulta RAG; se devuelve respuesta de respaldo desde documentación.");
            var best = ranked[0];
            var fallback = $"Esto es lo que encontré en la guía de «{best.Meta.ModuleLabel}» ({best.SectionTitle}):\n\n{TrimForFallback(best.Content)}";
            return new SupportAssistantResponse(fallback, ResolvedFromDocs: true, SuggestHumanEscalation: true, Citations: citations);
        }
    }

    private static bool IsChunkVisible(DocMeta meta, HashSet<string> allowedModules, bool isOwner, bool isPlatformAdmin)
    {
        if (meta.Audience == "admin") return isPlatformAdmin;
        if (meta.Audience == "all") return true;
        if (isOwner) return true;
        if (meta.Audience == "owner") return false;
        return meta.Audience == "module" && meta.RequiredModule is not null && allowedModules.Contains(meta.RequiredModule);
    }

    private IReadOnlyList<DocChunk> GetOrLoadChunks()
    {
        if (CachedChunks is not null) return CachedChunks;
        lock (CacheLock)
        {
            if (CachedChunks is not null) return CachedChunks;
            var docsDir = ResolveDocsDirectory();
            var list = new List<DocChunk>();

            if (docsDir is not null)
            {
                foreach (var meta in ManualCatalog)
                {
                    var fullPath = Path.Combine(docsDir, meta.FileName);
                    if (!File.Exists(fullPath)) continue;
                    var text = File.ReadAllText(fullPath, Encoding.UTF8);
                    list.AddRange(SplitMarkdownIntoChunks(meta, text));
                }
            }
            else
            {
                logger.LogWarning("No se encontró el directorio docs/manual-usuario para indexación RAG.");
            }

            CachedChunks = list;
            return CachedChunks;
        }
    }

    private string? ResolveDocsDirectory()
    {
        if (!string.IsNullOrWhiteSpace(options.Value.DocsPath) && Directory.Exists(options.Value.DocsPath))
            return options.Value.DocsPath;

        var startDirs = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
        foreach (var start in startDirs)
        {
            var dir = new DirectoryInfo(start);
            for (var depth = 0; depth < 7 && dir is not null; depth++)
            {
                var candidate = Path.Combine(dir.FullName, "docs", "manual-usuario");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
        }

        return null;
    }

    private static IEnumerable<DocChunk> SplitMarkdownIntoChunks(DocMeta meta, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var currentTitle = meta.ModuleLabel;
        var buffer = new StringBuilder();

        foreach (var line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal) || line.StartsWith("### ", StringComparison.Ordinal))
            {
                if (buffer.Length > 0)
                {
                    var content = buffer.ToString().Trim();
                    if (content.Length > 20)
                        yield return new DocChunk(meta, currentTitle, content, Normalize($"{meta.ModuleLabel} {currentTitle} {content}"));
                    buffer.Clear();
                }

                currentTitle = line.TrimStart('#', ' ').Trim();
            }
            else
            {
                buffer.AppendLine(line);
            }
        }

        if (buffer.Length > 0)
        {
            var content = buffer.ToString().Trim();
            if (content.Length > 20)
                yield return new DocChunk(meta, currentTitle, content, Normalize($"{meta.ModuleLabel} {currentTitle} {content}"));
        }
    }

    private static readonly string[][] SynonymGroups =
    [
        ["deshabilitar", "deshabilito", "desactivar", "desactivo", "inactivar", "inactivo", "bloquear", "suspender", "baja"],
        ["reactivar", "habilitar", "activar", "restaurar"],
        ["eliminar", "elimino", "borrar", "borro", "quitar", "quito", "archivar", "archivo", "ocultar", "despublicar"],
        ["usuario", "usuarios", "miembro", "miembros", "colaborador", "colaboradores", "empleado", "empleados", "personal", "equipo"],
        ["producto", "productos", "platillo", "platillos", "articulo", "articulos", "item", "comida"],
        ["catalogo", "catalogos", "menu", "menus", "carta"],
        ["categoria", "categorias", "seccion", "secciones"],
        ["contrasena", "clave", "password", "pass", "recuperar", "olvide", "restablecer"],
        ["imagen", "imagenes", "foto", "fotos", "fotografia", "miniatura"],
        ["pedido", "pedidos", "orden", "ordenes", "comanda"],
        ["domicilio", "envio", "reparto", "delivery", "direccion", "mapa", "ubicacion"],
        ["caja", "cajas", "cobro", "cobros", "cobrar", "pago", "pagos", "ticket", "recibo"],
        ["corte", "cierre", "arqueo", "cuadre", "efectivo", "gaveta", "relevo", "turno"],
        ["inventario", "stock", "existencias", "existencia", "almacen", "kardex"],
        ["plan", "planes", "precio", "precios", "costo", "mensualidad", "suscripcion", "paquete"],
        ["propietario", "owner", "administrador", "admin", "dueno", "transferir"],
        ["rol", "roles", "permiso", "permisos", "cajero", "cocinero", "mesero", "ventas"],
        ["cliente", "clientes", "directorio", "comprador", "promociones", "antiguedad", "publico"],
        ["horario", "horarios", "calendario", "apertura", "cierre", "cerrado", "abierto", "festivo", "atencion"],
        ["pagina", "paginas", "paginacion", "paginado", "tabla", "listado"],
        ["autocompletado", "autocompletar", "buscar", "buscador", "filtrar", "filtro"],
        ["oferta", "descuento", "tachado", "habitual", "comparacion", "rebaja"],
        ["fondo", "fondos", "marco", "marcos", "editorial", "editoriales", "temporada"],
        ["maestro", "propio", "sincronizar", "propagar"]
    ];

    private static List<DocChunk> RetrieveTopChunks(List<DocChunk> chunks, string rawQuery, int topK)
    {
        var normalizedQuery = Normalize(rawQuery);
        var tokens = Tokenize(normalizedQuery);
        if (tokens.Count == 0) return [];

        var synonyms = ExpandSynonyms(tokens);
        var scored = new List<(DocChunk Chunk, int Score)>();

        foreach (var chunk in chunks)
        {
            var titleNorm = Normalize($"{chunk.Meta.ModuleLabel} {chunk.SectionTitle}");
            var score = 0;

            if (titleNorm.Contains(normalizedQuery, StringComparison.Ordinal)) score += 30;
            if (chunk.NormalizedText.Contains(normalizedQuery, StringComparison.Ordinal)) score += 18;

            foreach (var token in tokens)
            {
                if (titleNorm.Contains(token, StringComparison.Ordinal)) score += 11;
                if (chunk.NormalizedText.Contains(token, StringComparison.Ordinal)) score += 5;
                else if (token.Length >= 4)
                {
                    var stem = token[..Math.Max(4, token.Length - 2)];
                    if (titleNorm.Contains(stem, StringComparison.Ordinal)) score += 4;
                    else if (chunk.NormalizedText.Contains(stem, StringComparison.Ordinal)) score += 2;
                }
            }

            foreach (var syn in synonyms)
            {
                if (titleNorm.Contains(syn, StringComparison.Ordinal)) score += 5;
                else if (chunk.NormalizedText.Contains(syn, StringComparison.Ordinal)) score += 2;
            }

            if (score >= 4)
            {
                scored.Add((chunk, score));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .Select(x => x.Chunk)
            .ToList();
    }

    private static List<string> ExpandSynonyms(List<string> tokens)
    {
        var primary = new HashSet<string>(tokens, StringComparer.Ordinal);
        var expanded = new HashSet<string>(StringComparer.Ordinal);

        foreach (var token in primary)
        {
            foreach (var group in SynonymGroups)
            {
                var matched = group.Any(g =>
                    g.Equals(token, StringComparison.Ordinal) ||
                    (token.Length >= 5 && (g.StartsWith(token[..^2], StringComparison.Ordinal) || token.StartsWith(g, StringComparison.Ordinal))));
                if (!matched) continue;

                foreach (var peer in group)
                {
                    if (!primary.Contains(peer)) expanded.Add(peer);
                }
            }
        }

        return expanded.ToList();
    }

    private static string Normalize(string input)
    {
        var formD = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            }
        }
        return MultiSpaceRegex().Replace(sb.ToString(), " ").Trim();
    }

    private static List<string> Tokenize(string normalized)
    {
        if (string.IsNullOrWhiteSpace(normalized)) return [];
        var raw = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t.Length >= 2).ToList();
        var filtered = raw.Where(t => !Stopwords.Contains(t)).ToList();
        return filtered.Count > 0 ? filtered : raw;
    }

    private static string TrimForFallback(string content)
    {
        return content.Length <= 650 ? content : content[..650].TrimEnd() + "…";
    }

    private async Task<string> BuildRoleScopedPlanContextAsync(HashSet<string> allowedModules, bool isOwner, CancellationToken ct)
    {
        var wantsCatalogs = isOwner || allowedModules.Contains("CATALOGS");
        var wantsCashier = isOwner || allowedModules.Contains("CASHIER");
        var wantsCustomers = isOwner || allowedModules.Contains("CUSTOMERS");
        if (!isOwner && !wantsCatalogs && !wantsCashier && !wantsCustomers)
            return string.Empty;

        try
        {
            var plans = await publicPlans.GetPublishedPlansAsync(ct);
            if (plans.Count == 0) return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("(Nota: Estas cifras son cuotas totales por plan, no límites de paginación en tablas ni reglas de interfaz.)");
            foreach (var p in plans)
            {
                static string Fmt(int v) => v < 0 ? "ilimitados" : v.ToString(CultureInfo.InvariantCulture);

                if (isOwner)
                {
                    var priceText = p.Price <= 0 ? "Gratis" : $"${p.Price:0.##} {p.Currency}/mes (IVA incluido)";
                    var cashierPart = p.CashRegisterLimit > 0 ? $", hasta {p.CashRegisterLimit} caja(s) física(s)" : string.Empty;
                    sb.AppendLine($"- Plan {p.Name} ({priceText}): {Fmt(p.CatalogLimit)} catálogo(s), {Fmt(p.CategoryLimit)} categoría(s), {Fmt(p.ProductLimit)} producto(s), hasta {p.UserLimit} usuario(s), {Fmt(p.CustomerLimit)} cliente(s){cashierPart}.");
                }
                else
                {
                    // Para usuarios no administradores: NUNCA se exponen precios, facturación ni límites de asientos.
                    var parts = new List<string>();
                    if (wantsCatalogs)
                        parts.Add($"{Fmt(p.CatalogLimit)} catálogo(s), {Fmt(p.CategoryLimit)} categoría(s) y {Fmt(p.ProductLimit)} producto(s)");
                    if (wantsCashier && p.CashRegisterLimit > 0)
                        parts.Add($"hasta {p.CashRegisterLimit} caja(s) física(s)");
                    if (wantsCustomers)
                        parts.Add($"{Fmt(p.CustomerLimit)} cliente(s)");

                    if (parts.Count > 0)
                        sb.AppendLine($"- Plan {p.Name}: {string.Join("; ", parts)}.");
                }
            }

            return sb.ToString().Trim();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No fue posible consultar los planes vigentes para enriquecer el contexto RAG.");
            return string.Empty;
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
