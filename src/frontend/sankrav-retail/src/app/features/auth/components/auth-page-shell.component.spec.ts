import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';

import { LocalizationService } from '../../../core/i18n/localization.service';
import { AuthPageShellComponent } from './auth-page-shell.component';

@Component({
  standalone: true,
  imports: [AuthPageShellComponent],
  template: `
    <app-auth-page-shell
      headingId="demo-heading"
      visualEyebrowKey="auth.eyebrow"
      visualTitleKey="auth.title"
      visualMetaKey="auth.meta"
      [loading]="loading()"
    >
      <h1 id="demo-heading">Sign in</h1>
    </app-auth-page-shell>
  `,
})
class TestHostComponent {
  readonly loading = signal(false);
}

describe('AuthPageShellComponent', () => {
  const setLanguage = vi.fn();
  const currentLanguage = signal<'en-IN' | 'hi-IN'>('en-IN');

  beforeEach(async () => {
    setLanguage.mockReset();
    currentLanguage.set('en-IN');
    await TestBed.configureTestingModule({
      imports: [
        TestHostComponent,
        TranslocoTestingModule.forRoot({
          langs: {
            en: {
              auth: { eyebrow: 'Retail Desk', title: 'Fast billing', meta: 'Offline ready' },
              common: { language: 'Language' },
              shell: {
                appName: 'Sankrav Retail',
                theme: {
                  cycle: 'Theme',
                  appearance: 'Appearance',
                  label: 'Mode',
                  palette: 'Palette',
                  light: 'Light',
                  dark: 'Dark',
                  system: 'System',
                },
              },
            },
          },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
      providers: [
        {
          provide: LocalizationService,
          useValue: {
            supportedLanguages: ['en-IN', 'hi-IN'] as const,
            currentLanguage,
            setLanguage,
          },
        },
      ],
    }).compileComponents();
  });

  it('projects content, wires aria-labelledby, toggles loading overlay, and forwards language changes', () => {
    const fixture = TestBed.createComponent(TestHostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    const card = root.querySelector<HTMLElement>('article.ib-auth-card');
    expect(card?.getAttribute('aria-labelledby')).toBe('demo-heading');
    expect(root.textContent).toContain('Sign in');
    expect(root.textContent).toContain('Fast billing');
    expect(root.querySelector('.ib-auth-form-overlay')).toBeNull();

    fixture.componentInstance.loading.set(true);
    fixture.detectChanges();
    expect(root.querySelector('.ib-auth-form-overlay')).not.toBeNull();

    const select = root.querySelector<HTMLSelectElement>('select#language');
    expect(select).not.toBeNull();
    if (select) {
      select.value = 'hi-IN';
      select.dispatchEvent(new Event('change'));
    }
    expect(setLanguage).toHaveBeenCalledWith('hi-IN');
  });
});
