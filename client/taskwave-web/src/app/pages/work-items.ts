import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ApiService } from '../core/api.service';
import { Comment, Project, WorkItem, priorities, workItemKinds } from '../core/models';

@Component({
  selector: 'app-work-items',
  imports: [ReactiveFormsModule, MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule],
  template: `
    <header class="section-head">
      <h1>Work</h1>
    </header>
    <mat-card>
      <mat-card-content>
        <form class="inline-form" [formGroup]="form" (ngSubmit)="create()">
          <mat-form-field appearance="outline">
            <mat-label>Project</mat-label>
            <mat-select formControlName="projectId">
              @for (project of projects(); track project.id) {
                <mat-option [value]="project.id">{{ project.key }} · {{ project.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Type</mat-label>
            <mat-select formControlName="kind">
              @for (kind of kinds; track kind) {
                <mat-option [value]="kind">{{ kind }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Priority</mat-label>
            <mat-select formControlName="priority">
              @for (priority of priorities; track priority) {
                <mat-option [value]="priority">{{ priority }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" class="grow">
            <mat-label>Title</mat-label>
            <input matInput formControlName="title" />
          </mat-form-field>
          <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">Add</button>
        </form>
        @if (error()) {
          <p class="error">{{ error() }}</p>
        }
      </mat-card-content>
    </mat-card>

    <div class="split">
      <section>
        @for (item of items(); track item.id) {
          <button type="button" class="row" [class.selected]="item.id === selected()?.id" (click)="open(item)">
            <strong>{{ item.code }}</strong>
            <span>{{ item.title }}</span>
            <em>{{ item.priority }} · {{ item.statusName }}</em>
          </button>
        } @empty {
          <p>No work items yet.</p>
        }
      </section>
      <section>
        @if (selected(); as item) {
          <h2>{{ item.code }} {{ item.title }}</h2>
          <p>{{ item.description || 'No description' }}</p>
          <h3>Comments</h3>
          @for (comment of comments(); track comment.id) {
            <p class="comment">{{ comment.body }}</p>
          }
          <form class="inline-form" [formGroup]="commentForm" (ngSubmit)="comment()">
            <mat-form-field appearance="outline" class="grow">
              <mat-label>Comment</mat-label>
              <input matInput formControlName="body" />
            </mat-form-field>
            <button mat-stroked-button type="submit" [disabled]="commentForm.invalid">Post</button>
          </form>
        } @else {
          <p>Select a work item to see comments.</p>
        }
      </section>
    </div>
  `
})
export class WorkItemsPage {
  private readonly api = inject(ApiService);
  private readonly formBuilder = inject(FormBuilder);
  readonly kinds = workItemKinds;
  readonly priorities = priorities;
  readonly projects = signal<Project[]>([]);
  readonly items = signal<WorkItem[]>([]);
  readonly comments = signal<Comment[]>([]);
  readonly selected = signal<WorkItem | null>(null);
  readonly error = signal('');
  readonly form = this.formBuilder.nonNullable.group({
    projectId: ['', Validators.required],
    kind: ['Task', Validators.required],
    priority: ['Medium', Validators.required],
    title: ['', Validators.required],
    description: ['']
  });
  readonly commentForm = this.formBuilder.nonNullable.group({
    body: ['', Validators.required]
  });

  constructor() {
    this.api.projects().subscribe({
      next: (page) => this.projects.set(page.items),
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not load projects.')
    });
    this.reload();
  }

  create() {
    const value = this.form.getRawValue();
    this.api.createWorkItem(value.projectId, value.kind, value.title, value.description, value.priority).subscribe({
      next: () => {
        this.form.patchValue({ title: '', description: '' });
        this.reload();
      },
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not create the work item.')
    });
  }

  open(item: WorkItem) {
    this.selected.set(item);
    this.api.comments(item.id).subscribe({
      next: (page) => this.comments.set(page.items),
      error: () => this.comments.set([])
    });
  }

  comment() {
    const item = this.selected();
    if (!item) {
      return;
    }
    this.api.addComment(item.id, this.commentForm.getRawValue().body).subscribe({
      next: () => {
        this.commentForm.reset();
        this.open(item);
      },
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not post the comment.')
    });
  }

  private reload() {
    this.api.workItems().subscribe({
      next: (page) => this.items.set(page.items),
      error: (err) => this.error.set(err?.error?.detail ?? 'Could not load work items.')
    });
  }
}
