import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatToolbarModule } from '@angular/material/toolbar';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule],
  template: `
    <mat-toolbar color="primary" class="toolbar">
      <span class="brand">TaskWave</span>
      <a mat-button routerLink="/projects" routerLinkActive="active">Projects</a>
      <a mat-button routerLink="/work-items" routerLinkActive="active">Work</a>
      <span class="spacer"></span>
      <span class="who">{{ auth.displayName() }}</span>
      <button mat-button type="button" (click)="auth.logout()">Sign out</button>
    </mat-toolbar>
    <main class="page">
      <router-outlet />
    </main>
  `
})
export class ShellPage {
  readonly auth = inject(AuthService);
}
