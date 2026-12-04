import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <mat-card class="auth-card">
      <mat-card-header>
        <mat-card-title>Sign in to TaskWave</mat-card-title>
      </mat-card-header>
      <mat-card-content>
        <form [formGroup]="form" (ngSubmit)="submit()">
          <mat-form-field appearance="outline">
            <mat-label>Email</mat-label>
            <input matInput type="email" formControlName="email" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Password</mat-label>
            <input matInput type="password" formControlName="password" />
          </mat-form-field>
          @if (error()) {
            <p class="error">{{ error() }}</p>
          }
          <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid || busy()">Sign in</button>
        </form>
      </mat-card-content>
      <mat-card-actions>
        <a mat-button routerLink="/register">Create an organization</a>
      </mat-card-actions>
    </mat-card>
  `
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(FormBuilder);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly form = this.formBuilder.nonNullable.group({
    email: ['admin@taskwave.local', Validators.required],
    password: ['ChangeMe!12345', Validators.required]
  });

  submit() {
    if (this.form.invalid) {
      return;
    }
    this.busy.set(true);
    this.error.set('');
    const value = this.form.getRawValue();
    this.auth.login(value.email, value.password).subscribe({
      next: () => void this.router.navigateByUrl('/projects'),
      error: (err) => {
        this.error.set(err?.error?.detail ?? 'Sign-in failed.');
        this.busy.set(false);
      }
    });
  }
}
