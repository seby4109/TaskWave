import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';
import { LoginPage } from './pages/login';
import { RegisterPage } from './pages/register';
import { ShellPage } from './pages/shell';
import { ProjectsPage } from './pages/projects';
import { WorkItemsPage } from './pages/work-items';

export const routes: Routes = [
  { path: 'login', component: LoginPage },
  { path: 'register', component: RegisterPage },
  {
    path: '',
    component: ShellPage,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'projects' },
      { path: 'projects', component: ProjectsPage },
      { path: 'work-items', component: WorkItemsPage }
    ]
  },
  { path: '**', redirectTo: 'projects' }
];
