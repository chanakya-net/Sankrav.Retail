import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { LucideGlobe } from '@lucide/angular';
import { IbThemeToggleComponent } from '@sankrav.retail/ui';

import { NATIVE_LANGUAGE_NAMES } from '../../../core/i18n/language.constants';
import { LocalizationService } from '../../../core/i18n/localization.service';
import { AuthKitStylesComponent } from '../../../shared/styles/ui-kit/auth-kit-styles.component';

@Component({
  selector: 'app-auth-page-shell',
  standalone: true,
  imports: [AuthKitStylesComponent, IbThemeToggleComponent, LucideGlobe, TranslocoPipe],
  templateUrl: './auth-page-shell.component.html',
  styles: ':host { display: contents; }',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuthPageShellComponent {
  private readonly localizationService = inject(LocalizationService);

  readonly headingId = input.required<string>();
  readonly visualEyebrowKey = input.required<string>();
  readonly visualTitleKey = input.required<string>();
  readonly visualMetaKey = input('shell.enterpriseSuite');
  readonly loading = input(false);

  readonly supportedLanguages = this.localizationService.supportedLanguages;
  readonly currentLanguage = this.localizationService.currentLanguage;
  readonly nativeLanguageNames = NATIVE_LANGUAGE_NAMES;

  async onLanguageChanged(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement | null;
    if (select) {
      await this.localizationService.setLanguage(select.value);
    }
  }
}
