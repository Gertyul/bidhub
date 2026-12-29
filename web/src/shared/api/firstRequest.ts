type FirstRequest = { url: string; response: Promise<Response> };

const arrivals = new WeakMap<Response, number>();
let first: FirstRequest | undefined;

const load = async (url: string) => {
  const response = await fetch(url);
  arrivals.set(response, Date.now());
  return response;
};

export const startFirstRequest = (path: string) => {
  const response = load(path);
  first = { url: new URL(path, window.location.origin).href, response };
  return response.then((loaded) => loaded.clone());
};

export const fetchOnce = async (request: Request) => {
  const started = first;
  if (started?.url !== request.url) return fetch(request);
  first = undefined;
  try {
    return await started.response;
  } catch {
    return fetch(request);
  }
};

export const arrivedAt = (response: Response) => arrivals.get(response) ?? Date.now();
