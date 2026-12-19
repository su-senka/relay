

/** The problem body the API sent with an error, for the codes and values a caller acts on. */
export interface ApiProblem {
  errorCode?: string;
  /** ASSIGNMENT_FIELD_CONFLICT: the fields changed meanwhile, with their values now. */
  current?: Record<string, unknown>;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
    public readonly problem?: ApiProblem,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

/** An error response as an ApiError: the readable message and, when there is one, its problem body. */
async function apiError(response: Response): Promise<ApiError> {
  const { message, problem } = await safeErrorDetail(response);
  return new ApiError(response.status, message, problem);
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
    throw await apiError(response);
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
  patch: <T>(url: string, body: unknown) => request<T>(url, { method: 'PATCH', body: JSON.stringify(body) }),
  delete: <T>(url: string) => request<T>(url, { method: 'DELETE' }),


  postForm: async <T>(url: string, form: FormData): Promise<T> => {
    const response = await fetch(url, { method: 'POST', headers: { 'X-CSRF': '1' }, body: form });

    if (!response.ok) {
      throw await apiError(response);
    }

    const text = await response.text();
    return (text ? JSON.parse(text) : undefined) as T;
  },


  putForm: async <T>(url: string, form: FormData): Promise<T> => {
    const response = await fetch(url, { method: 'PUT', headers: { 'X-CSRF': '1' }, body: form });

    if (!response.ok) {
      throw await apiError(response);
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

  /** A file built from a request body (the list export sends its filters). */
  downloadPost: async (url: string, body: unknown): Promise<{ blob: Blob; fileName: string }> => {
    const response = await fetch(url, {
      method: 'POST',
      headers: { 'X-CSRF': '1', 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    });

    if (!response.ok) {
      // The server's own words (an export too big for the cap says so), like every other call.
      throw await apiError(response);
    }

    const disposition = response.headers.get('Content-Disposition') ?? '';
    const fileName =
      /filename\*=UTF-8''([^;]+)/.exec(disposition)?.[1] ??
      /filename="?([^";]+)"?/.exec(disposition)?.[1] ??
      'export';

    return { blob: await response.blob(), fileName: decodeURIComponent(fileName) };
  },
};


async function safeErrorDetail(response: Response): Promise<{ message: string; problem?: ApiProblem }> {
  try {
    const text = await response.text();
    try {
      const problem = JSON.parse(text);
      // A validation problem carries its messages (written for people) in `errors`, and an
      // English title nobody should see.
      if (problem.errors && typeof problem.errors === 'object') {
        const messages = [...new Set(Object.values(problem.errors as Record<string, string[]>).flat())];
        if (messages.length > 0) return { message: messages.join(' '), problem };
      }
      return { message: problem.detail ?? problem.title ?? text, problem };
    } catch {
      return { message: text || `Request failed: ${response.status}` };
    }
  } catch {
    return { message: `Request failed: ${response.status}` };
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
