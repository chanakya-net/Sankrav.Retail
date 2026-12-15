import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';

import {
  SearchSegmentedFilterBarComponent,
  type SegmentedFilterOption,
} from './search-segmented-filter-bar.component';

type DemoFilter = 'all' | 'active' | 'inactive';

const DEMO_OPTIONS: readonly SegmentedFilterOption<DemoFilter>[] = [
  { label: 'common.all', value: 'all' },
  { label: 'customers.active', value: 'active' },
  { label: 'customers.inactive', value: 'inactive' },
];

async function setup(): Promise<{
  fixture: ComponentFixture<SearchSegmentedFilterBarComponent<DemoFilter>>;
  component: SearchSegmentedFilterBarComponent<DemoFilter>;
}> {
  await TestBed.configureTestingModule({
    imports: [
      SearchSegmentedFilterBarComponent,
      TranslocoTestingModule.forRoot({
        langs: {
          en: {
            common: { all: 'All', clear: 'Clear', status: 'Status' },
            customers: { active: 'Active', inactive: 'Inactive', searchPlaceholder: 'Search...' },
          },
        },
        translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        preloadLangs: true,
      }),
    ],
  }).compileComponents();

  const fixture = TestBed.createComponent(SearchSegmentedFilterBarComponent<DemoFilter>);
  fixture.componentRef.setInput('searchValue', '');
  fixture.componentRef.setInput('filterValue', 'all');
  fixture.componentRef.setInput('options', DEMO_OPTIONS);
  fixture.componentRef.setInput('searchPlaceholderKey', 'customers.searchPlaceholder');
  fixture.componentRef.setInput('filterGroupId', 'demo-status-filter');
  fixture.componentRef.setInput('filterAriaLabelKey', 'common.status');
  fixture.detectChanges();
  return { fixture, component: fixture.componentInstance };
}

describe('SearchSegmentedFilterBarComponent', () => {
  it('emits searchValueChange on input and clear', async () => {
    const { fixture, component } = await setup();
    const emitted: string[] = [];
    component.searchValueChange.subscribe((value) => emitted.push(value));

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    input.value = 'abc';
    input.dispatchEvent(new Event('input'));

    fixture.componentRef.setInput('searchValue', 'abc');
    fixture.detectChanges();

    const clearButton = fixture.nativeElement.querySelector(
      '.search-segmented-filter-bar__clear',
    ) as HTMLButtonElement;
    clearButton.click();

    expect(emitted).toEqual(['abc', '']);
  });

  it('renders segmented options with accessible pressed state and emits filterValueChange', async () => {
    const { fixture, component } = await setup();
    const emitted: DemoFilter[] = [];
    component.filterValueChange.subscribe((value) => emitted.push(value));

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('[data-status-filter-value]')?.textContent?.trim()).toBe('all');

    const buttons = host.querySelectorAll<HTMLButtonElement>('#demo-status-filter button');
    expect(buttons.length).toBe(3);
    expect(buttons[0].getAttribute('aria-pressed')).toBe('true');

    buttons[2].click();
    expect(emitted).toEqual(['inactive']);
  });

  it('binds placeholder and searchValue, focuses on focusSearch(), and selects on selectSearch()', async () => {
    const { fixture, component } = await setup();
    fixture.componentRef.setInput('searchValue', 'milk');
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const input = host.querySelector('input') as HTMLInputElement;
    expect(input.placeholder).toBe('Search...');
    expect(input.value).toBe('milk');

    const focusSpy = vi.spyOn(input, 'focus');
    const selectSpy = vi.spyOn(input, 'select');
    component.focusSearch();
    expect(focusSpy).toHaveBeenCalledTimes(1);
    expect(selectSpy).not.toHaveBeenCalled();

    component.selectSearch();
    expect(focusSpy).toHaveBeenCalledTimes(2);
    expect(selectSpy).toHaveBeenCalledTimes(1);
  });
});
