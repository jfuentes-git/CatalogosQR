import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ProblemDetails } from '../core/contracts';

@Component({
  selector: 'app-business-page',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './business-page.html',
  styleUrl: './business-page.css',
})
export class BusinessPage implements OnInit {
  businessName = '';
  whatsAppNumber = '';
  description = '';
  facebookUrl = '';
  instagramUrl = '';
  twitterUrl = '';
  streetAddress = '';
  neighborhood = '';
  city = '';
  state = '';
  postalCode = '';
  addressReference = '';

  readonly slug = signal('');
  readonly timeZoneId = signal('America/Mexico_City');
  readonly defaultCurrency = signal('MXN');

  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly success = signal('');
  readonly copied = signal(false);

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async save(): Promise<void> {
    if (!this.businessName.trim()) {
      this.error.set('El nombre del negocio es obligatorio.');
      return;
    }

    this.busy.set(true);
    this.error.set('');
    this.success.set('');

    try {
      const updated = await this.api.updateBusinessContact({
        businessName: this.businessName.trim(),
        whatsAppNumber: this.whatsAppNumber.trim() ? this.whatsAppNumber.trim() : null,
        description: this.description.trim() ? this.description.trim() : null,
        facebookUrl: this.facebookUrl.trim() ? this.facebookUrl.trim() : null,
        instagramUrl: this.instagramUrl.trim() ? this.instagramUrl.trim() : null,
        twitterUrl: this.twitterUrl.trim() ? this.twitterUrl.trim() : null,
        streetAddress: this.streetAddress.trim() ? this.streetAddress.trim() : null,
        neighborhood: this.neighborhood.trim() ? this.neighborhood.trim() : null,
        city: this.city.trim() ? this.city.trim() : null,
        state: this.state.trim() ? this.state.trim() : null,
        postalCode: this.postalCode.trim() ? this.postalCode.trim() : null,
        addressReference: this.addressReference.trim() ? this.addressReference.trim() : null,
      });

      this.businessName = updated.businessName;
      this.whatsAppNumber = updated.whatsAppNumber ?? '';
      this.description = updated.description ?? '';
      this.facebookUrl = updated.facebookUrl ?? '';
      this.instagramUrl = updated.instagramUrl ?? '';
      this.twitterUrl = updated.twitterUrl ?? '';
      this.streetAddress = updated.streetAddress ?? '';
      this.neighborhood = updated.neighborhood ?? '';
      this.city = updated.city ?? '';
      this.state = updated.state ?? '';
      this.postalCode = updated.postalCode ?? '';
      this.addressReference = updated.addressReference ?? '';
      this.slug.set(updated.slug ?? this.slug());
      this.timeZoneId.set(updated.timeZoneId ?? this.timeZoneId());
      this.defaultCurrency.set(updated.defaultCurrency ?? this.defaultCurrency());

      this.success.set('Datos del negocio actualizados exitosamente.');
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(
        problem?.detail || problem?.title || 'No se pudieron actualizar los datos del negocio.'
      );
    } finally {
      this.busy.set(false);
    }
  }

  async copyPublicUrl(): Promise<void> {
    const url = this.getPublicCatalogUrl();
    if (!url) return;
    try {
      await navigator.clipboard.writeText(url);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 2500);
    } catch {
      // Si el portapapeles del navegador no está disponible, no bloqueamos la experiencia
    }
  }

  getPublicCatalogUrl(): string {
    const currentSlug = this.slug();
    if (!currentSlug) return '';
    const origin = this.api.getPublicCatalogBaseUrl();
    return `${origin}/${currentSlug}`;
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const data = await this.api.businessContact();
      this.businessName = data.businessName ?? '';
      this.whatsAppNumber = data.whatsAppNumber ?? '';
      this.description = data.description ?? '';
      this.facebookUrl = data.facebookUrl ?? '';
      this.instagramUrl = data.instagramUrl ?? '';
      this.twitterUrl = data.twitterUrl ?? '';
      this.streetAddress = data.streetAddress ?? '';
      this.neighborhood = data.neighborhood ?? '';
      this.city = data.city ?? '';
      this.state = data.state ?? '';
      this.postalCode = data.postalCode ?? '';
      this.addressReference = data.addressReference ?? '';
      this.slug.set(data.slug ?? '');
      this.timeZoneId.set(data.timeZoneId ?? 'America/Mexico_City');
      this.defaultCurrency.set(data.defaultCurrency ?? 'MXN');
    } catch {
      this.error.set('No se pudo cargar la información del negocio.');
    } finally {
      this.loading.set(false);
    }
  }
}
