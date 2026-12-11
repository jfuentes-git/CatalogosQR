import { Component, ElementRef, OnDestroy, OnInit, ViewChild, computed, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import {
  BusinessOperatingHour,
  BusinessScheduleOverride,
  CatalogSummary,
  ProblemDetails
} from '../core/contracts';

interface CalendarDayCell {
  dateStr: string;
  dayNumber: number;
  inCurrentMonth: boolean;
  isOpen: boolean;
  openTime: string;
  closeTime: string;
  hasOverride: boolean;
  note?: string | null;
}

@Component({
  selector: 'app-business-page',
  standalone: true,
  imports: [CurrencyPipe, FormsModule, RouterLink],
  templateUrl: './business-page.html',
  styleUrl: './business-page.css',
})
export class BusinessPage implements OnInit, OnDestroy {
  private static leafletLoader: Promise<any> | null = null;
  @ViewChild('businessMapContainer') private mapContainer?: ElementRef<HTMLDivElement>;

  readonly activeTab = signal<'general' | 'schedule' | 'tariffs' | 'fulfillment'>('general');

  // Fulfillment methods state
  allowDelivery = true;
  allowPickup = true;
  allowDineIn = true;
  readonly fulfillmentBusy = signal(false);

  // Delivery tariffs & location state
  includeDeliveryFeeInOrders = false;
  autoCalculateDeliveryFee = false;
  deliveryBaseFee: number | null = 0;
  deliveryFeePerKm: number | null = 0;
  businessLatitude: number | null = null;
  businessLongitude: number | null = null;
  readonly tariffsBusy = signal(false);

  // Interactive map modal state for business location
  readonly showUseBusinessAddressPrompt = signal(false);
  readonly mapModalOpen = signal(false);
  readonly mapLoading = signal(false);
  readonly mapSearching = signal(false);
  readonly mapError = signal('');
  readonly mapInfo = signal('');
  mapSearchQuery = '';
  readonly mapResults = signal<{ display_name: string; lat: string; lon: string }[]>([]);
  readonly mapDraftLat = signal<number | null>(null);
  readonly mapDraftLng = signal<number | null>(null);
  private leafletMap: any = null;
  private leafletMarker: any = null;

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

  // Catalog preview modal state
  readonly showCatalogModal = signal(false);
  readonly catalogsLoading = signal(false);
  readonly allCatalogs = signal<CatalogSummary[]>([]);
  selectedCatalogSlug = '';

  readonly publishedCatalogs = computed(() =>
    this.allCatalogs().filter(c => c.status === 'Published')
  );

  readonly draftCatalogsCount = computed(() =>
    this.allCatalogs().filter(c => c.status === 'Draft').length
  );

  // Schedule tab state
  readonly scheduleLoading = signal(false);
  readonly scheduleBusy = signal(false);
  enforceOperatingHours = false;
  weeklyHours: BusinessOperatingHour[] = [];
  readonly overrides = signal<BusinessScheduleOverride[]>([]);
  readonly calendarYear = signal(new Date().getFullYear());
  readonly calendarMonth = signal(new Date().getMonth() + 1); // 1-12

  readonly editingDate = signal<string | null>(null);
  overrideIsOpen = true;
  overrideOpenTime = '09:00';
  overrideCloseTime = '21:00';
  overrideNote = '';
  overrideExists = false;

  readonly dayLabels: Record<number, string> = {
    1: 'Lunes',
    2: 'Martes',
    3: 'Miércoles',
    4: 'Jueves',
    5: 'Viernes',
    6: 'Sábado',
    0: 'Domingo'
  };

  readonly calendarTitle = computed(() => {
    const d = new Date(this.calendarYear(), this.calendarMonth() - 1, 1);
    return d.toLocaleDateString('es-MX', { month: 'long', year: 'numeric' });
  });

  readonly calendarDays = computed<CalendarDayCell[]>(() => {
    const year = this.calendarYear();
    const month = this.calendarMonth();
    const first = new Date(year, month - 1, 1);
    const daysInMonth = new Date(year, month, 0).getDate();
    const startOffset = (first.getDay() + 6) % 7; // Monday = 0

    const weeklyMap = new Map<number, BusinessOperatingHour>(this.weeklyHours.map(w => [w.dayOfWeek, w]));
    const overrideMap = new Map<string, BusinessScheduleOverride>(this.overrides().map(o => [o.date, o]));

    const cells: CalendarDayCell[] = [];
    for (let i = 0; i < startOffset; i++) {
      cells.push({
        dateStr: `pad-${i}`,
        dayNumber: 0,
        inCurrentMonth: false,
        isOpen: false,
        openTime: '',
        closeTime: '',
        hasOverride: false
      });
    }

    for (let day = 1; day <= daysInMonth; day++) {
      const d = new Date(year, month - 1, day);
      const dateStr = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
      const ov = overrideMap.get(dateStr);
      const wk = weeklyMap.get(d.getDay());

      cells.push({
        dateStr,
        dayNumber: day,
        inCurrentMonth: true,
        isOpen: ov ? ov.isOpen : (wk?.isOpen ?? false),
        openTime: ov ? (ov.openTime ?? '') : (wk?.openTime ?? '09:00'),
        closeTime: ov ? (ov.closeTime ?? '') : (wk?.closeTime ?? '21:00'),
        hasOverride: Boolean(ov),
        note: ov?.note ?? null
      });
    }

    return cells;
  });

  constructor(private api: ApiService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  ngOnDestroy(): void {
    if (this.leafletMap) {
      this.leafletMap.remove();
      this.leafletMap = null;
      this.leafletMarker = null;
    }
  }

  async openCatalogPreviewModal(): Promise<void> {
    this.showCatalogModal.set(true);
    this.catalogsLoading.set(true);
    this.error.set('');
    try {
      const list = await this.api.catalogs();
      this.allCatalogs.set(list);
      const published = list.filter(c => c.status === 'Published');
      this.selectedCatalogSlug = published[0]?.slug ?? '';
    } catch {
      this.allCatalogs.set([]);
      this.selectedCatalogSlug = '';
    } finally {
      this.catalogsLoading.set(false);
    }
  }

  closeCatalogPreviewModal(): void {
    this.showCatalogModal.set(false);
  }

  openSelectedCatalog(): void {
    if (!this.selectedCatalogSlug) return;
    const base = this.api.getPublicCatalogBaseUrl();
    const url = `${base}/${encodeURIComponent(this.selectedCatalogSlug)}`;
    window.open(url, '_blank', 'noopener,noreferrer');
    this.showCatalogModal.set(false);
  }

  async switchTab(tab: 'general' | 'schedule' | 'tariffs' | 'fulfillment'): Promise<void> {
    this.activeTab.set(tab);
    this.error.set('');
    this.success.set('');
    if (tab === 'schedule' && this.weeklyHours.length === 0) {
      await this.loadSchedule();
    }
  }

  estimatedExampleAtKm(km: number): number {
    const base = Math.max(0, Number(this.deliveryBaseFee ?? 0));
    const perKm = this.autoCalculateDeliveryFee ? Math.max(0, Number(this.deliveryFeePerKm ?? 0)) : 0;
    return Math.round((base + km * perKm) * 100) / 100;
  }

  async saveFulfillmentMethods(): Promise<void> {
    if (!this.allowDelivery && !this.allowPickup && !this.allowDineIn) {
      this.error.set('Debes mantener habilitado al menos un método de entrega.');
      return;
    }
    this.fulfillmentBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const updated = await this.api.updateBusinessFulfillmentMethods({
        allowDelivery: this.allowDelivery,
        allowPickup: this.allowPickup,
        allowDineIn: this.allowDineIn,
      });
      this.allowDelivery = updated.allowDelivery ?? true;
      this.allowPickup = updated.allowPickup ?? true;
      this.allowDineIn = updated.allowDineIn ?? true;
      this.success.set('Métodos de entrega actualizados correctamente.');
    } catch (err: unknown) {
      const problem = err as { error?: ProblemDetails; message?: string };
      this.error.set(problem?.error?.detail || problem?.error?.title || 'No se pudieron guardar los métodos de entrega.');
    } finally {
      this.fulfillmentBusy.set(false);
    }
  }

  async saveDeliveryTariffs(): Promise<void> {
    if (this.includeDeliveryFeeInOrders && this.autoCalculateDeliveryFee && (this.businessLatitude === null || this.businessLongitude === null)) {
      this.error.set('Para activar el cálculo automático por distancia debes fijar primero la ubicación de tu negocio en el mapa.');
      return;
    }
    this.tariffsBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const updated = await this.api.updateBusinessDeliveryTariffs({
        includeDeliveryFeeInOrders: this.includeDeliveryFeeInOrders,
        autoCalculateDeliveryFee: this.includeDeliveryFeeInOrders && this.autoCalculateDeliveryFee,
        deliveryBaseFee: this.deliveryBaseFee !== null && this.deliveryBaseFee !== undefined ? Number(this.deliveryBaseFee) : null,
        deliveryFeePerKm: this.deliveryFeePerKm !== null && this.deliveryFeePerKm !== undefined ? Number(this.deliveryFeePerKm) : null,
        latitude: this.businessLatitude,
        longitude: this.businessLongitude
      });
      this.includeDeliveryFeeInOrders = Boolean(updated.includeDeliveryFeeInOrders);
      this.autoCalculateDeliveryFee = Boolean(updated.autoCalculateDeliveryFee);
      this.deliveryBaseFee = updated.deliveryBaseFee ?? 0;
      this.deliveryFeePerKm = updated.deliveryFeePerKm ?? 0;
      this.businessLatitude = updated.latitude ?? null;
      this.businessLongitude = updated.longitude ?? null;
      this.success.set('Configuración de tarifas de entrega guardada correctamente.');
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(problem?.detail || problem?.title || 'No se pudo guardar la configuración de tarifas.');
    } finally {
      this.tariffsBusy.set(false);
    }
  }

  formattedBusinessAddress(): string {
    return [this.streetAddress, this.neighborhood, this.city, this.state, this.postalCode]
      .map(s => s.trim())
      .filter(Boolean)
      .join(', ');
  }

  hasSufficientBusinessAddress(): boolean {
    const hasStreet = Boolean(this.streetAddress.trim());
    const hasLocality = Boolean(this.city.trim() || this.state.trim() || this.postalCode.trim());
    return hasStreet && hasLocality;
  }

  requestBusinessMapLocation(): void {
    this.error.set('');
    this.showUseBusinessAddressPrompt.set(true);
  }

  closeSuccessModal(): void {
    this.success.set('');
  }

  closeUseBusinessAddressPrompt(): void {
    this.showUseBusinessAddressPrompt.set(false);
  }

  chooseUseBusinessAddress(useSavedAddress: boolean): void {
    this.showUseBusinessAddressPrompt.set(false);
    this.openBusinessMapModal(useSavedAddress);
  }

  openBusinessMapModal(useSavedAddress = false): void {
    this.mapError.set('');
    this.mapInfo.set('');
    this.mapResults.set([]);
    this.mapDraftLat.set(this.businessLatitude);
    this.mapDraftLng.set(this.businessLongitude);
    this.mapSearchQuery = useSavedAddress ? this.formattedBusinessAddress() : '';
    this.mapModalOpen.set(true);
    this.mapLoading.set(true);

    globalThis.setTimeout(async () => {
      try {
        const L = await this.loadLeaflet();
        await this.initBusinessMap(L, useSavedAddress);
      } catch {
        this.mapError.set('No se pudo cargar el mapa interactivo. Verifica tu conexión e intenta de nuevo.');
      } finally {
        this.mapLoading.set(false);
      }
    }, 0);
  }

  closeBusinessMapModal(): void {
    if (this.leafletMap) {
      this.leafletMap.remove();
      this.leafletMap = null;
      this.leafletMarker = null;
    }
    this.mapModalOpen.set(false);
  }

  confirmBusinessMapLocation(): void {
    const lat = this.mapDraftLat();
    const lng = this.mapDraftLng();
    if (lat !== null && lng !== null) {
      this.businessLatitude = Math.round(lat * 1_000_000) / 1_000_000;
      this.businessLongitude = Math.round(lng * 1_000_000) / 1_000_000;
    }
    this.closeBusinessMapModal();
  }

  async searchBusinessMapAddress(fromSavedBusinessAddress = false): Promise<boolean> {
    const q = this.mapSearchQuery.trim();
    if (!q) return false;
    this.mapSearching.set(true);
    this.mapError.set('');
    this.mapInfo.set('');
    try {
      const res = await fetch(`https://nominatim.openstreetmap.org/search?format=json&limit=5&addressdetails=1&accept-language=es&q=${encodeURIComponent(q)}`);
      if (!res.ok) throw new Error('search failed');
      const results = await res.json() as { display_name: string; lat: string; lon: string }[];
      this.mapResults.set(results);
      if (!results.length) {
        this.mapError.set(
          fromSavedBusinessAddress
            ? 'No pudimos ubicar automáticamente la dirección registrada en Información del negocio porque falta información o no es lo suficientemente precisa. Por favor selecciona manualmente la ubicación en el mapa.'
            : 'No encontramos resultados. Intenta con calle, colonia y ciudad o arrastra el pin en el mapa.'
        );
        return false;
      } else {
        this.selectBusinessMapResult(results[0]);
        if (fromSavedBusinessAddress) {
          this.mapInfo.set('Ubicación cargada automáticamente desde Información del negocio → Dirección. Verifica el marcador y pulsa «Usar esta ubicación».');
        }
        return true;
      }
    } catch {
      this.mapError.set(
        fromSavedBusinessAddress
          ? 'No se pudo consultar la ubicación automática de tu dirección. Selecciona manualmente el punto en el mapa.'
          : 'No se pudo consultar el buscador de direcciones.'
      );
      return false;
    } finally {
      this.mapSearching.set(false);
    }
  }

  selectBusinessMapResult(item: { display_name: string; lat: string; lon: string }): void {
    const lat = parseFloat(item.lat);
    const lon = parseFloat(item.lon);
    if (Number.isNaN(lat) || Number.isNaN(lon)) return;
    this.mapDraftLat.set(lat);
    this.mapDraftLng.set(lon);
    if (this.leafletMap && this.leafletMarker) {
      this.leafletMap.setView([lat, lon], 16);
      this.leafletMarker.setLatLng([lat, lon]);
    }
  }

  useCurrentLocationForBusiness(silent = false): void {
    if (!navigator.geolocation) {
      if (!silent) this.mapError.set('Tu navegador no soporta geolocalización.');
      return;
    }
    this.mapSearching.set(true);
    if (!silent) this.mapError.set('');
    navigator.geolocation.getCurrentPosition(
      pos => {
        const { latitude, longitude } = pos.coords;
        this.mapDraftLat.set(latitude);
        this.mapDraftLng.set(longitude);
        if (this.leafletMap && this.leafletMarker) {
          this.leafletMap.setView([latitude, longitude], 16);
          this.leafletMarker.setLatLng([latitude, longitude]);
        }
        this.mapSearching.set(false);
      },
      () => {
        if (!silent) this.mapError.set('No se pudo obtener tu ubicación actual. Verifica los permisos del navegador.');
        this.mapSearching.set(false);
      },
      { enableHighAccuracy: true, timeout: 10000 }
    );
  }

  private loadLeaflet(): Promise<any> {
    if ((globalThis as any).L) return Promise.resolve((globalThis as any).L);
    if (BusinessPage.leafletLoader) return BusinessPage.leafletLoader;
    BusinessPage.leafletLoader = new Promise((resolve, reject) => {
      if (!document.getElementById('leaflet-css')) {
        const link = document.createElement('link');
        link.id = 'leaflet-css';
        link.rel = 'stylesheet';
        link.href = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.css';
        document.head.appendChild(link);
      }
      const script = document.createElement('script');
      script.src = 'https://unpkg.com/leaflet@1.9.4/dist/leaflet.js';
      script.async = true;
      script.onload = () => resolve((globalThis as any).L);
      script.onerror = () => reject(new Error('Leaflet failed to load'));
      document.head.appendChild(script);
    });
    return BusinessPage.leafletLoader;
  }

  private async initBusinessMap(L: any, useSavedAddress: boolean): Promise<void> {
    const container = this.mapContainer?.nativeElement;
    if (!container) return;
    if (this.leafletMap) {
      this.leafletMap.remove();
      this.leafletMap = null;
      this.leafletMarker = null;
    }
    const startLat = this.businessLatitude ?? 19.4326;
    const startLng = this.businessLongitude ?? -99.1332;
    const zoom = this.businessLatitude !== null ? 16 : 13;
    this.leafletMap = L.map(container).setView([startLat, startLng], zoom);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap'
    }).addTo(this.leafletMap);
    this.leafletMarker = L.marker([startLat, startLng], { draggable: true }).addTo(this.leafletMap);
    this.mapDraftLat.set(startLat);
    this.mapDraftLng.set(startLng);

    this.leafletMap.on('click', (e: any) => {
      this.leafletMarker.setLatLng([e.latlng.lat, e.latlng.lng]);
      this.mapDraftLat.set(e.latlng.lat);
      this.mapDraftLng.set(e.latlng.lng);
    });
    this.leafletMarker.on('dragend', () => {
      const pos = this.leafletMarker.getLatLng();
      this.mapDraftLat.set(pos.lat);
      this.mapDraftLng.set(pos.lng);
    });
    globalThis.setTimeout(() => this.leafletMap?.invalidateSize(), 120);

    if (useSavedAddress) {
      if (!this.hasSufficientBusinessAddress()) {
        this.mapError.set('Falta información en Información del negocio → Dirección (al menos calle y ciudad, estado o código postal). Por favor selecciona manualmente tu ubicación en el mapa.');
      } else {
        await this.searchBusinessMapAddress(true);
      }
    } else if (this.businessLatitude === null) {
      this.useCurrentLocationForBusiness(true);
    }
  }

  async changeMonth(delta: number): Promise<void> {
    let m = this.calendarMonth() + delta;
    let y = this.calendarYear();
    if (m < 1) { m = 12; y--; }
    if (m > 12) { m = 1; y++; }
    this.calendarYear.set(y);
    this.calendarMonth.set(m);
    await this.loadSchedule();
  }

  async saveWeeklySchedule(): Promise<void> {
    this.scheduleBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      const updated = await this.api.saveWeeklySchedule(this.enforceOperatingHours, this.weeklyHours);
      this.enforceOperatingHours = updated.enforceOperatingHours;
      this.weeklyHours = updated.weeklyHours.map(x => ({ ...x }));
      this.overrides.set(updated.overrides);
      this.success.set('Horarios de atención guardados y aplicados al calendario.');
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(problem?.detail || problem?.title || 'No se pudieron guardar los horarios.');
    } finally {
      this.scheduleBusy.set(false);
    }
  }

  openDayOverride(cell: CalendarDayCell): void {
    if (!cell.inCurrentMonth) return;
    this.editingDate.set(cell.dateStr);
    this.overrideIsOpen = cell.isOpen;
    this.overrideOpenTime = cell.openTime || '09:00';
    this.overrideCloseTime = cell.closeTime || '21:00';
    this.overrideNote = cell.note ?? '';
    this.overrideExists = cell.hasOverride;
    this.error.set('');
  }

  closeDayOverride(): void {
    this.editingDate.set(null);
  }

  async saveDayOverride(): Promise<void> {
    const date = this.editingDate();
    if (!date) return;
    this.scheduleBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      await this.api.saveScheduleOverride({
        date,
        isOpen: this.overrideIsOpen,
        openTime: this.overrideIsOpen ? this.overrideOpenTime : null,
        closeTime: this.overrideIsOpen ? this.overrideCloseTime : null,
        note: this.overrideNote.trim() || null
      });
      this.editingDate.set(null);
      await this.loadSchedule();
      this.success.set(`Horario especial guardado para el ${date}.`);
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(problem?.detail || problem?.title || 'No se pudo guardar el horario especial.');
    } finally {
      this.scheduleBusy.set(false);
    }
  }

  async removeDayOverride(): Promise<void> {
    const date = this.editingDate();
    if (!date) return;
    this.scheduleBusy.set(true);
    this.error.set('');
    this.success.set('');
    try {
      await this.api.deleteScheduleOverride(date);
      this.editingDate.set(null);
      await this.loadSchedule();
      this.success.set(`Se restauró el horario semanal habitual para el ${date}.`);
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(problem?.detail || problem?.title || 'No se pudo restaurar el horario.');
    } finally {
      this.scheduleBusy.set(false);
    }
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

      this.success.set('Configuración del negocio actualizada exitosamente.');
    } catch (err: unknown) {
      const problem = (err as { error?: ProblemDetails }).error;
      this.error.set(
        problem?.detail || problem?.title || 'No se pudo actualizar la configuración del negocio.'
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
    } catch {}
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
      this.businessLatitude = data.latitude ?? null;
      this.businessLongitude = data.longitude ?? null;
      this.includeDeliveryFeeInOrders = Boolean(data.includeDeliveryFeeInOrders);
      this.autoCalculateDeliveryFee = Boolean(data.autoCalculateDeliveryFee);
      this.deliveryBaseFee = data.deliveryBaseFee ?? 0;
      this.deliveryFeePerKm = data.deliveryFeePerKm ?? 0;
      this.allowDelivery = data.allowDelivery ?? true;
      this.allowPickup = data.allowPickup ?? true;
      this.allowDineIn = data.allowDineIn ?? true;
      this.slug.set(data.slug ?? '');
      this.timeZoneId.set(data.timeZoneId ?? 'America/Mexico_City');
      this.defaultCurrency.set(data.defaultCurrency ?? 'MXN');
    } catch {
      this.error.set('No se pudo cargar la información del negocio.');
    } finally {
      this.loading.set(false);
    }
  }

  private async loadSchedule(): Promise<void> {
    this.scheduleLoading.set(true);
    try {
      const data = await this.api.businessSchedule(this.calendarYear(), this.calendarMonth());
      this.enforceOperatingHours = data.enforceOperatingHours;
      this.weeklyHours = data.weeklyHours.map(x => ({ ...x }));
      this.overrides.set(data.overrides);
    } catch {
      this.error.set('No se pudieron cargar los horarios de atención.');
    } finally {
      this.scheduleLoading.set(false);
    }
  }
}
