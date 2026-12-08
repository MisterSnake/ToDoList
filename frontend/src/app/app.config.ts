import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { apiBaseUrlInterceptor } from './core/config/api-base-url.interceptor';
import { problemDetailsInterceptor } from './core/http/problem-details.interceptor';
import { pendingCallsInterceptor } from './core/server-starting/pending-calls.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(routes, withComponentInputBinding()),
    provideNativeDateAdapter(),
    provideHttpClient(
      withInterceptors([authInterceptor, problemDetailsInterceptor, pendingCallsInterceptor, apiBaseUrlInterceptor]),
    ),
  ],
};
