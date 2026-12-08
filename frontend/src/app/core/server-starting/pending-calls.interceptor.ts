import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { PendingCallsStore } from './pending-calls-store';

/**
 * Records every backend call while it is in flight. It sets no time limit: an idle server can take about a
 * minute to answer. It runs before the API base URL is added, so backend calls still have relative URLs.
 */
export const pendingCallsInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/') || request.url.startsWith('//')) {
    return next(request);
  }

  const end = inject(PendingCallsStore).begin();

  return next(request).pipe(finalize(end));
};
