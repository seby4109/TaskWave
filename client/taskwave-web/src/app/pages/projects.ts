import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ApiService } from '../core/api.service';
import { Project } from '../core/models';

@Component({
  selector: 'app-projects',
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <header class="section-head">
      <h1>Projects</h1>
    </header>
    <mat-card>
      <mat-card-content>
        <form class="inline-form" [formGroup]="form" (ngSubmit)="create()">
          <mat-form-field appearance="outline">
            <mat-label>Key</mat-label>
            <input matInput formControlName="key" maxlength="10" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Name</mat-label>
            <input matInput formControlName="name" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="grow">
            <mat-label>Description</mat-label>
            <input matInput formControlName="description" />
          </mat-form-field>
          <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">Create</button>
        </form>
        @if (error()) {
          <p class="error">{{ error() }}</p>
        }
      </mat-card-content>
    </mat-card>
    <div class="grid">
      @for (project of projects(); track project.id) {
        <mat-card>
          <mat-card-title>{{ project.key }}</mat-card-title>
          <mat-card-content>
            <h2>{{ project.name }}</h2>
            <p>{{ project.description || 'No description' }}</p>
          </mat-card-content>
        </mat-card>
      } @empty {
        <p>No projects yet.</p>
      }
    </div>
  `
})
export class ProjectsPage {
  private readonly api = inject(ApiService);
  private readonly formBuilder = inject(FormBuilder);
  readonly projects = signal<Project[]>([]);
  readonly error = signal('');
  readonly form = this.formBuilder.nonNullable.group({
    key: ['', Validators.required],
    name: ['', Validators.required],
    description: ['']
  });

  constructor() {
    this.reload();
  }

  create() {
    const value = this.form.getRawValue();
    this.api.createProject(value.key, value.name, value.description).subscribe({
      next: () => {
        this.form.reset();
        this.error.set('');
        this.reload();
      },
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not create the project.')
    });
  }

  private reload() {
    this.api.projects().subscribe({
      next: (page) => this.projects.set(page.items),
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not load projects.')
    });
  }
}
