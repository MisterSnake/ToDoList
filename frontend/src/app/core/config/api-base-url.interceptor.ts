import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { APP_CONFIG } from './app-config';

/**
 * Sends backend calls to the configured API. It must be the last interceptor: the ones before it recognize
 * backend calls by their relative URL, and the token is only attached to those.
 */
export const apiBaseUrlInterceptor: HttpInterceptorFn = (request, next) => {
  const base = inject(APP_CONFIG).apiBaseUrl.replace(/\/+$/, '');

  return next(base && isBackendPath(request.url) ? request.clone({ url: base + request.url }) : request);
};

function isBackendPath(url: string): boolean {
  return url.startsWith('/api/') || url === '/health' || url.startsWith('/health?');
}
