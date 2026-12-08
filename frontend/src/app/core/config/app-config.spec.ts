import { loadAppConfig } from './app-config';

describe('loadAppConfig', () => {
  const answering = (body: string, status = 200) =>
    vi.fn<typeof fetch>().mockResolvedValue(new Response(body, { status }));
  const configured = (apiBaseUrl: unknown) => answering(JSON.stringify({ apiBaseUrl }));

  it('requests the configuration file of the application, never from the cache', async () => {
    const fetchFile = configured('');

    await loadAppConfig(fetchFile);

    expect(fetchFile).toHaveBeenCalledExactlyOnceWith('/config.json', { cache: 'no-store' });
  });

  it.each(['https://api.example.net', 'http://localhost:5080', 'https://example.net/backend'])(
    'accepts the absolute URL %s',
    async (url) => {
      await expect(loadAppConfig(configured(url))).resolves.toEqual({ apiBaseUrl: url });
    },
  );

  it('accepts an empty value, which means the same origin', async () => {
    await expect(loadAppConfig(configured(''))).resolves.toEqual({ apiBaseUrl: '' });
  });

  it('removes a trailing slash', async () => {
    await expect(loadAppConfig(configured('https://api.example.net/'))).resolves.toEqual({
      apiBaseUrl: 'https://api.example.net',
    });
  });

  it.each([
    'api.example.net',
    '/api',
    '//api.example.net',
    'https:api.example.net',
    'ftp://api.example.net',
    'https://',
    'https://api.example.net?x=1',
    ' ',
    null,
    42,
    undefined,
  ])('refuses the value %s', async (value) => {
    await expect(loadAppConfig(configured(value))).rejects.toThrow('apiBaseUrl');
  });

  it.each([
    ['an error status', answering('{"apiBaseUrl":""}', 404)],
    ['something that is not JSON', answering('<!doctype html>')],
    ['JSON that is not an object', answering('null')],
    ['no answer', vi.fn<typeof fetch>().mockRejectedValue(new TypeError('Failed to fetch'))],
  ])('fails on %s', async (_, fetchFile) => {
    await expect(loadAppConfig(fetchFile)).rejects.toThrow();
  });
});
