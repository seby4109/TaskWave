export interface TokenResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
  userId: string;
  organizationId: string;
  displayName: string;
  email: string;
  permissions: string[];
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface Project {
  id: string;
  organizationId: string;
  key: string;
  name: string;
  description?: string;
  workflowId?: string;
  createdAt: string;
  updatedAt: string;
}

export interface WorkItem {
  id: string;
  projectId: string;
  code: string;
  number: number;
  title: string;
  description?: string;
  kind: string;
  typeName: string;
  priority: string;
  statusId: string;
  statusName: string;
  assigneeId?: string;
  reporterId: string;
  createdAt: string;
  updatedAt: string;
}

export interface Comment {
  id: string;
  workItemId: string;
  authorId: string;
  body: string;
  createdAt: string;
}

export const workItemKinds = ['Bug', 'Task', 'Story', 'Epic', 'Incident', 'Problem', 'ChangeRequest', 'Feature'];
export const priorities = ['Low', 'Medium', 'High', 'Critical', 'Blocker'];
