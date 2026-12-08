import { startApplication } from './start-application';

describe('startApplication', () => {
  const answering = (body: string, status = 200) =>
    vi.fn<typeof fetch>().mockResolvedValue(new Response(body, { status }));

  let page: Document;
  let bootstrap: ReturnType<typeof vi.fn<() => Promise<unknown>>>;
  let reload: ReturnType<typeof vi.fn<() => void>>;

  beforeEach(() => {
    page = document.implementation.createHTMLDocument();
    page.body.innerHTML = '<app-root></app-root>';
    bootstrap = vi.fn<() => Promise<unknown>>().mockResolvedValue(undefined);
    reload = vi.fn<() => void>();
  });

  const start = (fetchFile: typeof fetch) => startApplication(bootstrap, { fetch: fetchFile, page, reload });
  const alert = () => page.querySelector('[role="alert"]');

  it('starts the application with the loaded configuration', async () => {
    await start(answering('{"apiBaseUrl":"https://api.example.net/"}'));

    expect(bootstrap).toHaveBeenCalledExactlyOnceWith({ apiBaseUrl: 'https://api.example.net' });
    expect(alert()).toBeNull();
  });

  it.each([
    ['cannot be loaded', answering('', 404)],
    ['is invalid', answering('{"apiBaseUrl":"nonsense"}')],
  ])('does not start, and says so, when the configuration %s', async (_, fetchFile) => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);

    await start(fetchFile);

    expect(bootstrap).not.toHaveBeenCalled();
    expect(alert()?.textContent).toContain('The application could not be started.');
  });

  it('reloads the page when the user retries', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    await start(answering('', 500));

    page.querySelector<HTMLButtonElement>('button')!.click();

    expect(reload).toHaveBeenCalledOnce();
  });
});
