import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { Comment, Paged, Project, WorkItem } from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiUrl;

  projects(page = 1) {
    return this.http.get<Paged<Project>>(`${this.base}/projects`, { params: new HttpParams().set('page', page).set('pageSize', 50) });
  }

  createProject(key: string, name: string, description: string) {
    return this.http.post<Project>(`${this.base}/projects`, { key, name, description });
  }

  workItems(projectId?: string) {
    let params = new HttpParams().set('page', 1).set('pageSize', 100);
    if (projectId) {
      params = params.set('projectId', projectId);
    }
    return this.http.get<Paged<WorkItem>>(`${this.base}/work-items`, { params });
  }

  createWorkItem(projectId: string, kind: string, title: string, description: string, priority: string) {
    return this.http.post<WorkItem>(`${this.base}/work-items`, {
      projectId,
      kind,
      title,
      description,
      priority,
      statusId: null,
      assigneeId: null,
      parentId: null,
      storyPoints: null
    });
  }

  comments(workItemId: string) {
    return this.http.get<Paged<Comment>>(`${this.base}/comments`, {
      params: new HttpParams().set('workItemId', workItemId).set('pageSize', 100)
    });
  }

  addComment(workItemId: string, body: string) {
    return this.http.post<Comment>(`${this.base}/comments`, { workItemId, body });
  }

  search(query: string) {
    return this.http.get<Array<{ entityId: string; kind: string; title: string; snippet: string }>>(`${this.base}/search`, {
      params: new HttpParams().set('q', query)
    });
  }
}
