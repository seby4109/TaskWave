import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { environment } from '../../environments/environment';
import { TokenResponse } from './models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  readonly accessToken = signal<string | null>(localStorage.getItem('tw.access'));
  readonly refreshToken = signal<string | null>(localStorage.getItem('tw.refresh'));
  readonly displayName = signal<string | null>(localStorage.getItem('tw.name'));
  readonly email = signal<string | null>(localStorage.getItem('tw.email'));
  readonly isAuthenticated = computed(() => !!this.accessToken());

  login(email: string, password: string) {
    return this.http
      .post<TokenResponse>(`${environment.apiUrl}/auth/login`, { email, password, organizationId: null, captchaToken: null })
      .pipe(tap((response) => this.persist(response)));
  }

  register(email: string, password: string, displayName: string, organizationName: string) {
    return this.http
      .post<TokenResponse>(`${environment.apiUrl}/auth/register`, {
        email,
        password,
        displayName,
        organizationName,
        acceptTerms: true,
        captchaToken: null
      })
      .pipe(tap((response) => this.persist(response)));
  }

  logout() {
    const refreshToken = this.refreshToken();
    if (refreshToken) {
      this.http.post(`${environment.apiUrl}/auth/logout`, { refreshToken }).subscribe({ error: () => undefined });
    }
    localStorage.removeItem('tw.access');
    localStorage.removeItem('tw.refresh');
    localStorage.removeItem('tw.name');
    localStorage.removeItem('tw.email');
    this.accessToken.set(null);
    this.refreshToken.set(null);
    this.displayName.set(null);
    this.email.set(null);
    void this.router.navigateByUrl('/login');
  }

  private persist(response: TokenResponse) {
    localStorage.setItem('tw.access', response.accessToken);
    localStorage.setItem('tw.refresh', response.refreshToken);
    localStorage.setItem('tw.name', response.displayName);
    localStorage.setItem('tw.email', response.email);
    this.accessToken.set(response.accessToken);
    this.refreshToken.set(response.refreshToken);
    this.displayName.set(response.displayName);
    this.email.set(response.email);
  }
}
