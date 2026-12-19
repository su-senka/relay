

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

export const UNAUTHORIZED = 401;

async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, {
    ...init,
    headers: {
      'X-CSRF': '1',
      ...(init?.body ? { 'Content-Type': 'application/json' } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    throw new ApiError(response.status, await safeErrorDetail(response));
  }

  
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const http = {
  get: <T>(url: string) => request<T>(url),
  post: <T>(url: string, body?: unknown, headers?: Record<string, string>) =>
    request<T>(url, {
      method: 'POST',
      body: body === undefined ? undefined : JSON.stringify(body),
      headers,
    }),
  put: <T>(url: string, body?: unknown) =>
    request<T>(url, { method: 'PUT', body: body === undefined ? undefined : JSON.stringify(body) }),
  delete: <T>(url: string) => request<T>(url, { method: 'DELETE' }),

  
  postForm: async <T>(url: string, form: FormData): Promise<T> => {
    const response = await fetch(url, { method: 'POST', headers: { 'X-CSRF': '1' }, body: form });

    if (!response.ok) {
      throw new ApiError(response.status, await safeErrorDetail(response));
    }

    const text = await response.text();
    return (text ? JSON.parse(text) : undefined) as T;
  },

  
  putForm: async <T>(url: string, form: FormData): Promise<T> => {
    const response = await fetch(url, { method: 'PUT', headers: { 'X-CSRF': '1' }, body: form });

    if (!response.ok) {
      throw new ApiError(response.status, await safeErrorDetail(response));
    }

    const text = await response.text();
    return (text ? JSON.parse(text) : undefined) as T;
  },

  
  getBlob: async (url: string): Promise<Blob | null> => {
    const response = await fetch(url, { headers: { 'X-CSRF': '1' } });

    if (response.status === 404) return null;
    if (!response.ok) {
      throw new ApiError(response.status, `GET ${url} failed: ${response.status}`);
    }

    return response.blob();
  },

  
  download: async (url: string): Promise<{ blob: Blob; fileName: string }> => {
    const response = await fetch(url, { headers: { 'X-CSRF': '1' } });

    if (!response.ok) {
      throw new ApiError(response.status, `GET ${url} failed: ${response.status}`);
    }

    const disposition = response.headers.get('Content-Disposition') ?? '';
    const fileName =
      /filename\*=UTF-8''([^;]+)/.exec(disposition)?.[1] ??
      /filename="?([^";]+)"?/.exec(disposition)?.[1] ??
      'attachment';

    return { blob: await response.blob(), fileName: decodeURIComponent(fileName) };
  },
};


async function safeErrorDetail(response: Response): Promise<string> {
  try {
    const text = await response.text();
    try {
      const problem = JSON.parse(text);
      return problem.detail ?? problem.title ?? text;
    } catch {
      return text || `Request failed: ${response.status}`;
    }
  } catch {
    return `Request failed: ${response.status}`;
  }
}


export function saveBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  anchor.click();
  URL.revokeObjectURL(url);
}
