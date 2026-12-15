import type { AuthTokenResponse } from "@/features/auth/authTypes";

export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errorCode?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly errorCode?: string;
  readonly traceId?: string;
  readonly validationErrors?: Record<string, string[]>;

  constructor(
    message: string,
    status: number,
    errorCode?: string,
    traceId?: string,
    validationErrors?: Record<string, string[]>
  ) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.errorCode = errorCode;
    this.traceId = traceId;
    this.validationErrors = validationErrors;
  }
}

export interface SystemHealthResponse {
  service: string;
  organization: string;
  status: string;
  environment: string;
  databaseStatus: string;
  jwtSecretConfigured: boolean;
  timestampUtc: string;
  version: string;
}

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "";

let inMemoryAccessToken: string | null = null;
let singleFlightRefresh: Promise<AuthTokenResponse | null> | null = null;
let unauthorizedHandler: (() => void) | null = null;

export function setAccessToken(token: string | null) {
  inMemoryAccessToken = token;
}

export function getAccessToken() {
  return inMemoryAccessToken;
}

export function setUnauthorizedHandler(handler: (() => void) | null) {
  unauthorizedHandler = handler;
}

const SKIP_REFRESH_PATHS = new Set([
  "/api/auth/login",
  "/api/auth/refresh",
  "/api/auth/forgot-password",
  "/api/auth/reset-password",
]);

export async function refreshAccessTokenSingleFlight(): Promise<AuthTokenResponse | null> {
  if (!singleFlightRefresh) {
    singleFlightRefresh = (async () => {
      try {
        const response = await fetch(`${API_BASE_URL}/api/auth/refresh`, {
          method: "POST",
          headers: {
            "X-Requested-With": "ClaimBridge",
            "Content-Type": "application/json",
          },
          credentials: "include",
        });

        if (!response.ok) {
          inMemoryAccessToken = null;
          return null;
        }

        const data = (await response.json()) as AuthTokenResponse;
        inMemoryAccessToken = data.accessToken;
        return data;
      } catch {
        inMemoryAccessToken = null;
        return null;
      } finally {
        singleFlightRefresh = null;
      }
    })();
  }

  return singleFlightRefresh;
}

async function parseErrorResponse(response: Response): Promise<ApiError> {
  let problem: ProblemDetails | null = null;
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    problem = null;
  }

  const firstValidationMsg = problem?.errors
    ? Object.values(problem.errors).flat()[0]
    : undefined;

  return new ApiError(
    firstValidationMsg ||
      problem?.detail ||
      problem?.title ||
      `Request failed with status ${response.status}`,
    response.status,
    problem?.errorCode,
    problem?.traceId,
    problem?.errors
  );
}

export async function apiRequest<T>(
  path: string,
  init: RequestInit = {},
  allowRetry = true
): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set("X-Requested-With", "ClaimBridge");
  if (!headers.has("Content-Type") && !(init.body instanceof FormData)) {
    headers.set("Content-Type", "application/json");
  }
  if (inMemoryAccessToken) {
    headers.set("Authorization", `Bearer ${inMemoryAccessToken}`);
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers,
    credentials: "include",
  });

  if (response.status === 401 && allowRetry && !SKIP_REFRESH_PATHS.has(path)) {
    const refreshed = await refreshAccessTokenSingleFlight();
    if (refreshed) {
      return apiRequest<T>(path, init, false);
    }
    unauthorizedHandler?.();
  }

  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function fetchSystemHealth(): Promise<SystemHealthResponse> {
  return apiRequest<SystemHealthResponse>("/api/health");
}

export async function apiDownloadBlob(
  path: string,
  allowRetry = true
): Promise<{ blob: Blob; contentType: string }> {
  const headers = new Headers({ "X-Requested-With": "ClaimBridge" });
  if (inMemoryAccessToken) {
    headers.set("Authorization", `Bearer ${inMemoryAccessToken}`);
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    method: "GET",
    headers,
    credentials: "include",
  });

  if (response.status === 401 && allowRetry) {
    const refreshed = await refreshAccessTokenSingleFlight();
    if (refreshed) {
      return apiDownloadBlob(path, false);
    }
    unauthorizedHandler?.();
  }

  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  const blob = await response.blob();
  return {
    blob,
    contentType: response.headers.get("Content-Type") ?? "application/octet-stream",
  };
}
