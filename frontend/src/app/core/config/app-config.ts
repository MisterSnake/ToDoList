import { InjectionToken } from '@angular/core';

/** Settings that differ between deployments of the same build. */
export interface AppConfig {
  /** Absolute URL of the backend without a trailing slash, or empty for the application's own origin. */
  readonly apiBaseUrl: string;
}

const CONFIG_URL = '/config.json';

/** The loaded configuration. The application provides it at startup; on its own it means the same origin. */
export const APP_CONFIG = new InjectionToken<AppConfig>('APP_CONFIG', {
  providedIn: 'root',
  factory: () => ({ apiBaseUrl: '' }),
});

/**
 * Reads the configuration file served next to the application. It rejects, rather than guessing a URL, when
 * the file cannot be loaded or is invalid.
 */
export async function loadAppConfig(fetchFile: typeof fetch): Promise<AppConfig> {
  const response = await fetchFile(CONFIG_URL, { cache: 'no-store' });

  if (!response.ok) {
    throw new Error(`${CONFIG_URL} answered with status ${response.status}.`);
  }

  const body = (await response.json()) as { apiBaseUrl?: unknown } | null;

  return { apiBaseUrl: parseApiBaseUrl(body?.apiBaseUrl) };
}

function parseApiBaseUrl(value: unknown): string {
  if (value === '') {
    return '';
  }

  // The pattern is needed because URL also accepts forms such as "https:host".
  if (typeof value === 'string' && /^https?:\/\/[^?#]+$/i.test(value) && URL.canParse(value)) {
    return value.replace(/\/+$/, '');
  }

  throw new Error(`apiBaseUrl in ${CONFIG_URL} must be empty or an absolute http or https URL.`);
}
