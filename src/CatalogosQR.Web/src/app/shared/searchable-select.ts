import { Component, ElementRef, HostListener, computed, inject, input, output, signal } from '@angular/core';

export interface SearchableSelectOption {
  value: string;
  label: string;
  meta?: string;
}

@Component({
  selector: 'app-searchable-select',
  standalone: true,
  templateUrl: './searchable-select.html',
  styleUrl: './searchable-select.css',
})
export class SearchableSelectComponent {
  private readonly host = inject(ElementRef<HTMLElement>);

  readonly options = input<readonly SearchableSelectOption[]>([]);
  readonly value = input<string>('');
  readonly placeholder = input<string>('Escribe para buscar…');
  readonly emptyText = input<string>('Sin coincidencias');
  readonly ariaLabel = input<string>('Seleccionar opción');
  readonly disabled = input<boolean>(false);

  readonly valueChange = output<string>();

  readonly open = signal(false);
  readonly query = signal('');
  readonly activeIndex = signal(0);

  readonly selectedLabel = computed(() => {
    const current = this.value();
    if (!current) return '';
    return this.options().find(o => o.value === current)?.label ?? '';
  });

  readonly displayValue = computed(() => (this.open() ? this.query() : this.selectedLabel()));

  readonly filteredOptions = computed(() => {
    const q = this.normalize(this.query());
    const all = this.options();
    if (!q) return all;
    return all.filter(o =>
      this.normalize(o.label).includes(q) ||
      (o.meta ? this.normalize(o.meta).includes(q) : false)
    );
  });

  @HostListener('document:mousedown', ['$event'])
  onDocumentMouseDown(event: MouseEvent): void {
    if (!this.open()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  onFocus(): void {
    if (this.disabled()) return;
    this.query.set('');
    this.open.set(true);
    const idx = this.filteredOptions().findIndex(o => o.value === this.value());
    this.activeIndex.set(idx >= 0 ? idx : 0);
  }

  onInput(event: Event): void {
    const text = (event.target as HTMLInputElement).value;
    this.query.set(text);
    if (!this.open()) this.open.set(true);
    this.activeIndex.set(0);
  }

  onKeyDown(event: KeyboardEvent): void {
    const list = this.filteredOptions();
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      if (!this.open()) {
        this.onFocus();
        return;
      }
      if (list.length) {
        this.activeIndex.set((this.activeIndex() + 1) % list.length);
      }
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      if (this.open() && list.length) {
        this.activeIndex.set((this.activeIndex() - 1 + list.length) % list.length);
      }
    } else if (event.key === 'Enter' && this.open()) {
      event.preventDefault();
      const target = list[this.activeIndex()];
      if (target) this.selectOption(target);
    } else if (event.key === 'Escape' && this.open()) {
      event.preventDefault();
      this.close();
    }
  }

  toggleDropdown(event: MouseEvent): void {
    event.preventDefault();
    if (this.disabled()) return;
    if (this.open()) {
      this.close();
    } else {
      this.onFocus();
    }
  }

  selectOption(option: SearchableSelectOption, event?: MouseEvent): void {
    if (event) {
      event.preventDefault();
      event.stopPropagation();
    }
    this.valueChange.emit(option.value);
    this.close();
  }

  private close(): void {
    this.open.set(false);
    this.query.set('');
  }

  private normalize(text: string): string {
    return text
      .trim()
      .toLowerCase()
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '');
  }
}
