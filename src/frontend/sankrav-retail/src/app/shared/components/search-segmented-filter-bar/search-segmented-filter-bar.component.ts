import {
  type ElementRef,
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  Output,
  viewChild,
} from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { IbKbdComponent } from '@sankrav.retail/ui';
import { LucideSearch, LucideX } from '@lucide/angular';

export interface SegmentedFilterOption<T extends string = string> {
  readonly label: string;
  readonly value: T;
}

@Component({
  selector: 'app-search-segmented-filter-bar',
  standalone: true,
  imports: [IbKbdComponent, LucideSearch, LucideX, TranslocoPipe],
  templateUrl: './search-segmented-filter-bar.component.html',
  styleUrl: './search-segmented-filter-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchSegmentedFilterBarComponent<T extends string = string> {
  readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');

  @Input({ required: true }) searchValue = '';
  @Input({ required: true }) filterValue!: T;
  @Input({ required: true }) options: readonly SegmentedFilterOption<T>[] = [];
  @Input({ required: true }) searchPlaceholderKey = '';
  @Input({ required: true }) filterGroupId = '';
  @Input({ required: true }) filterAriaLabelKey = 'common.status';

  @Input() searchAriaLabelKey?: string;
  @Input() searchInputId?: string;
  @Input() searchInputType: 'text' | 'search' = 'text';
  @Input() searchMaxLength: number | null = null;
  @Input() layout: 'panel' | 'inline' = 'panel';

  @Output() readonly searchValueChange = new EventEmitter<string>();
  @Output() readonly filterValueChange = new EventEmitter<T>();

  focusSearch(): void {
    this.searchInput()?.nativeElement.focus();
  }

  selectSearch(): void {
    const el = this.searchInput()?.nativeElement;
    if (el) {
      el.focus();
      el.select();
    }
  }

  onSearchInput(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    if (input) {
      this.searchValueChange.emit(input.value);
    }
  }

  onFilterChange(value: T): void {
    this.filterValueChange.emit(value);
  }

  clearSearch(): void {
    this.searchValueChange.emit('');
  }
}
