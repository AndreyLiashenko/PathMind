import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { UiLanguageService } from '../../core/services/ui-language.service';

interface SimulationShellCopy {
  eyebrow: string;
  title: string;
  tabs: {
    monitor: string;
    congestion: string;
    routes: string;
    clusters: string;
  };
}

@Component({
  selector: 'app-simulation-page',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './simulation-page.component.html',
  styleUrl: './simulation-page.component.scss'
})
export class SimulationPageComponent {
  private readonly uiLanguage = inject(UiLanguageService);
  readonly copy: Record<'uk' | 'en', SimulationShellCopy> = {
    uk: {
      eyebrow: 'Робочий простір симуляції',
      title: 'Запускай трафік і переглядай адаптивну маршрутизацію в одному місці.',
      tabs: {
        monitor: 'Монітор',
        congestion: 'Затори',
        routes: 'Маршрути',
        clusters: 'Кластери'
      }
    },
    en: {
      eyebrow: 'Simulation workspace',
      title: 'Run traffic and inspect adaptive routing in one place.',
      tabs: {
        monitor: 'Monitor',
        congestion: 'Congestion',
        routes: 'Routes',
        clusters: 'Clusters'
      }
    }
  } as const;

  get text(): SimulationShellCopy {
    return this.copy[this.uiLanguage.language()];
  }

  get tabs(): Array<{ label: string; route: string }> {
    return [
      { label: this.text.tabs.monitor, route: '/simulation/monitor' },
      { label: this.text.tabs.congestion, route: '/simulation/congestion' },
      { label: this.text.tabs.routes, route: '/simulation/routes' },
      { label: this.text.tabs.clusters, route: '/simulation/clusters' }
    ];
  }
}
