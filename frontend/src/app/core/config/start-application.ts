import { AppConfig, loadAppConfig } from './app-config';

export interface StartupEnvironment {
  fetch: typeof fetch;
  page: Document;
  reload: () => void;
}

/** Loads the configuration and only then starts the application, so that no backend call is sent before it. */
export async function startApplication(
  bootstrap: (config: AppConfig) => Promise<unknown>,
  environment: StartupEnvironment,
): Promise<void> {
  let config: AppConfig;

  try {
    config = await loadAppConfig(environment.fetch);
  } catch (error) {
    console.error(error);
    showStartupFailure(environment);
    return;
  }

  await bootstrap(config);
}

// Plain DOM, because there is no application to render into. Styled by the global styles.
function showStartupFailure({ page, reload }: StartupEnvironment): void {
  const panel = page.createElement('div');
  panel.className = 'startup-error';
  panel.setAttribute('role', 'alert');

  const message = page.createElement('p');
  message.textContent = 'The application could not be started.';

  const retry = page.createElement('button');
  retry.type = 'button';
  retry.textContent = 'Retry';
  retry.addEventListener('click', () => reload());

  panel.append(message, retry);
  (page.querySelector('app-root') ?? page.body).replaceChildren(panel);
}
