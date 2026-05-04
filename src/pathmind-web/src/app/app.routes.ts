import { Routes } from '@angular/router';
import { AboutPageComponent } from './features/about/about-page.component';
import { DashboardPageComponent } from './features/dashboard/dashboard-page.component';
import { HomePageComponent } from './features/home/home-page.component';
import { SimulationClustersPageComponent } from './features/simulation/simulation-clusters-page.component';
import { SimulationCongestionPageComponent } from './features/simulation/simulation-congestion-page.component';
import { SimulationMonitorPageComponent } from './features/simulation/simulation-monitor-page.component';
import { SimulationPageComponent } from './features/simulation/simulation-page.component';

export const routes: Routes = [
  { path: '', component: HomePageComponent, title: 'PathMind | Home' },
  {
    path: 'simulation',
    component: SimulationPageComponent,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'monitor' },
      { path: 'monitor', component: SimulationMonitorPageComponent, title: 'PathMind | Simulation Monitor' },
      { path: 'congestion', component: SimulationCongestionPageComponent, title: 'PathMind | Congestion Map' },
      { path: 'routes', component: DashboardPageComponent, title: 'PathMind | Route Workbench' },
      { path: 'clusters', component: SimulationClustersPageComponent, title: 'PathMind | Cluster View' },
      { path: 'model', pathMatch: 'full', redirectTo: 'clusters' }
    ]
  },
  { path: 'dashboard', component: DashboardPageComponent, title: 'PathMind | Dashboard' },
  { path: 'about', component: AboutPageComponent, title: 'PathMind | About' },
  { path: '**', redirectTo: '' }
];
