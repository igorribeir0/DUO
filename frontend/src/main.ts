import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient } from '@angular/common/http';
import { LOCALE_ID, isDevMode } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localePt from '@angular/common/locales/pt';
import { DuoShell } from './app/duo-shell';

registerLocaleData(localePt);

bootstrapApplication(DuoShell, {
  providers: [
    provideHttpClient(),
    {
      provide: LOCALE_ID,
      useValue: 'pt-BR'
    }
  ]
}).then(() => {
  if (!isDevMode() && window.isSecureContext && 'serviceWorker' in navigator) {
    navigator.serviceWorker.register('/duo-sw.js', { updateViaCache: 'none' })
      .catch(error => console.warn('DUO: service worker indisponível.', error));
  }
}).catch(error => console.error(error));