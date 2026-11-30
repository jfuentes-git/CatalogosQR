import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { CustomerSummary, CustomersOverviewResponse, ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-customers-page',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe],
  templateUrl: './customers-page.html',
  styleUrl: './customers-page.css'
})
export class CustomersPage implements OnInit {
  readonly overview = signal<CustomersOverviewResponse | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly togglingId = signal<string | null>(null);
  readonly error = signal('');
  readonly success = signal('');

  readonly search = signal('');
  readonly statusFilter = signal<'all' | 'active' | 'inactive'>('all');

  readonly showModal = signal(false);
  readonly editingId = signal<string | null>(null);
  formName = '';
  formPhone = '';
  formEmail = '';
  formAddress = '';

  constructor(private readonly api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  readonly filteredItems = computed(() => {
    const items = this.overview()?.items ?? [];
    const q = this.search().trim().toLowerCase();
    const st = this.statusFilter();
    return items.filter(c => {
      if (st === 'active' && !c.isActive) return false;
      if (st === 'inactive' && c.isActive) return false;
      if (!q) return true;
      return `${c.name} ${c.phone ?? ''} ${c.email ?? ''} ${c.deliveryAddress ?? ''}`.toLowerCase().includes(q);
    });
  });

  tenureLabel(days: number): string {
    if (days <= 0) return 'Hoy';
    if (days === 1) return '1 día';
    if (days < 30) return `${days} días`;
    const months = Math.floor(days / 30);
    if (months < 12) return months === 1 ? '1 mes' : `${months} meses`;
    const years = Math.floor(months / 12);
    return years === 1 ? '1 año' : `${years} años`;
  }

  openCreateModal(): void {
    this.editingId.set(null);
    this.formName = '';
    this.formPhone = '';
    this.formEmail = '';
    this.formAddress = '';
    this.error.set('');
    this.showModal.set(true);
  }

  openEditModal(item: CustomerSummary): void {
    if (item.isGeneralPublic) return;
    this.editingId.set(item.id);
    this.formName = item.name;
    this.formPhone = item.phone ?? '';
    this.formEmail = item.email ?? '';
    this.formAddress = item.deliveryAddress ?? '';
    this.error.set('');
    this.showModal.set(true);
  }

  closeModal(): void {
    this.showModal.set(false);
  }

  async saveCustomer(): Promise<void> {
    if (!this.formName.trim()) {
      this.error.set('El nombre del cliente es obligatorio.');
      return;
    }
    const phoneDigits = this.formPhone.replace(/\D+/g, '');
    if (phoneDigits.length < 7) {
      this.error.set('El teléfono del cliente es obligatorio y debe contener al menos 7 dígitos.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const payload = {
        name: this.formName.trim(),
        phone: this.formPhone.trim(),
        email: this.formEmail.trim() || null,
        deliveryAddress: this.formAddress.trim() || null
      };
      if (this.editingId()) {
        await this.api.updateCustomer(this.editingId()!, payload);
        this.success.set('Cliente actualizado correctamente.');
      } else {
        await this.api.createCustomer(payload);
        this.success.set('Cliente registrado correctamente.');
      }
      this.showModal.set(false);
      await this.load();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo guardar el cliente.');
    } finally {
      this.busy.set(false);
    }
  }

  async toggleStatus(item: CustomerSummary): Promise<void> {
    if (item.isGeneralPublic) return;
    this.togglingId.set(item.id);
    this.error.set('');
    this.success.set('');
    try {
      await this.api.setCustomerStatus(item.id, !item.isActive);
      this.success.set(item.isActive ? `Cliente «${item.name}» inactivado.` : `Cliente «${item.name}» reactivado.`);
      await this.load();
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo cambiar el estado del cliente.');
    } finally {
      this.togglingId.set(null);
    }
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      this.overview.set(await this.api.customersOverview());
    } catch (err: unknown) {
      const body = (err as { error?: ProblemDetails }).error;
      this.error.set(body?.detail || body?.title || 'No se pudo consultar el directorio de clientes.');
    } finally {
      this.loading.set(false);
    }
  }
}
