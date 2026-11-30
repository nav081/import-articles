import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

type Query = Record<string, string | number | undefined | null>;

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);
  private readonly base = '/api';

  get<T>(path: string, query?: Query): Observable<T> {
    return this.http.get<T>(`${this.base}/${path}`, { params: toParams(query) });
  }

  blob(path: string): Observable<Blob> {
    return this.http.get(`${this.base}/${path}`, { responseType: 'blob' });
  }

  post<T>(path: string, body: unknown = {}): Observable<T> {
    return this.http.post<T>(`${this.base}/${path}`, body);
  }

  put<T>(path: string, body: unknown): Observable<T> {
    return this.http.put<T>(`${this.base}/${path}`, body);
  }

  delete(path: string): Observable<unknown> {
    return this.http.delete(`${this.base}/${path}`);
  }
}

function toParams(query?: Query): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value !== undefined && value !== null && value !== '') params = params.set(key, String(value));
  }
  return params;
}

/** Extracts the friendly `error` message the API returns, falling back to a generic one. */
export function errorMessage(err: unknown, fallback = 'Something went wrong. Please try again.'): string {
  const body = (err as { error?: { error?: string } })?.error;
  return body?.error ?? fallback;
}
