import { captureEntry } from './app/core/auth/account-entry';
import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';

captureEntry();
bootstrapApplication(App, appConfig)
  // eslint-disable-next-line no-console -- Preserve server startup diagnostics.
  .catch(() => console.error('Application unavailable'));
