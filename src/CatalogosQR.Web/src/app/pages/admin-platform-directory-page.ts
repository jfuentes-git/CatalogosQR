import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { ApiService } from '../core/api.service';
import {
  AdminPlatformBusinessItem,
  AdminPlatformCustomerItem,
  AdminPlatformPaymentItem
} from '../core/contracts';

type AdminSection = 'customers' | 'businesses' | 'payments';

@Component({
  selector: 'app-admin-platform-directory-page',
  standalone: true,
  imports: [DatePipe, CurrencyPipe, FormsModule],
  templateUrl: './admin-platform-directory-page.html',
  styleUrl: './admin-platform-directory-page.css'
})
export class AdminPlatformDirectoryPage implements OnInit {
  readonly section: AdminSection;
  readonly loading = signal(true);
  readonly error = signal('');
  readonly search = signal('');
  readonly statusFilter = signal('all');

  readonly customers = signal<AdminPlatformCustomerItem[]>([]);
  readonly expandedOwners = signal<Record<string, boolean>>({});
  readonly businesses = signal<AdminPlatformBusinessItem[]>([]);
  readonly payments = signal<AdminPlatformPaymentItem[]>([]);

  constructor(private readonly api: ApiService, route: ActivatedRoute) {
    this.section = (route.snapshot.data['section'] as AdminSection) || 'customers';
  }

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  toggleExpand(userId: string): void {
    this.expandedOwners.update(curr => ({ ...curr, [userId]: !curr[userId] }));
  }

  isExpanded(userId: string): boolean {
    return Boolean(this.expandedOwners()[userId]);
  }

  readonly filteredCustomers = computed(() => {
    const q = this.search().trim().toLowerCase();
    const st = this.statusFilter();
    return this.customers().filter(c => {
      if (st === 'active' && !c.isActive) return false;
      if (st === 'inactive' && c.isActive) return false;
      if (!q) return true;
      const attachedText = (c.attachedUsers ?? []).map(u => `${u.displayName} ${u.email} ${u.roleName ?? ''}`).join(' ');
      return `${c.displayName} ${c.email} ${c.businessName ?? ''} ${c.roleName ?? ''} ${attachedText}`.toLowerCase().includes(q);
    });
  });

  readonly filteredBusinesses = computed(() => {
    const q = this.search().trim().toLowerCase();
    const st = this.statusFilter();
    return this.businesses().filter(b => {
      if (st !== 'all' && b.planCode.toUpperCase() !== st) return false;
      if (!q) return true;
      return `${b.name} ${b.slug} ${b.ownerName ?? ''} ${b.ownerEmail ?? ''} ${b.location ?? ''}`.toLowerCase().includes(q);
    });
  });

  readonly filteredPayments = computed(() => {
    const q = this.search().trim().toLowerCase();
    const st = this.statusFilter();
    return this.payments().filter(p => {
      if (st !== 'all' && p.status.toLowerCase() !== st) return false;
      if (!q) return true;
      return `${p.businessName} ${p.planName} ${p.reference ?? ''} ${p.method}`.toLowerCase().includes(q);
    });
  });

  readonly approvedPaymentsTotal = computed(() =>
    this.filteredPayments()
      .filter(p => p.status === 'Approved')
      .reduce((acc, p) => acc + p.amount, 0)
  );

  paymentStatusLabel(status: string): string {
    return ({
      Approved: 'Aprobado',
      PendingReview: 'Pendiente revisión',
      Pending: 'Pendiente',
      Rejected: 'Rechazado',
      Canceled: 'Cancelado'
    } as Record<string, string>)[status] ?? status;
  }

  paymentMethodLabel(method: string): string {
    return ({
      BankTransfer: 'Transferencia',
      MercadoPagoCard: 'Tarjeta MP',
      MercadoPagoOxxo: 'OXXO MP'
    } as Record<string, string>)[method] ?? method;
  }

  subStatusLabel(status: string): string {
    return ({
      Active: 'Activa',
      PendingActivation: 'Pendiente',
      Suspended: 'Suspendida',
      Canceled: 'Cancelada',
      Expired: 'Vencida'
    } as Record<string, string>)[status] ?? status;
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      if (this.section === 'customers') {
        this.customers.set(await this.api.adminPlatformCustomers());
      } else if (this.section === 'businesses') {
        this.businesses.set(await this.api.adminPlatformBusinesses());
      } else {
        this.payments.set(await this.api.adminPlatformPayments());
      }
    } catch (error: unknown) {
      const status = (error as { status?: number }).status;
      this.error.set(
        status === 401 || status === 403
          ? 'Acceso restringido. Inicia sesión con una cuenta de superadministrador.'
          : 'No se pudo cargar la información administrativa.'
      );
    } finally {
      this.loading.set(false);
    }
  }
}
