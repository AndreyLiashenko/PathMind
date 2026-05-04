import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiLanguageService } from '../../core/services/ui-language.service';

interface HomePageCopy {
  eyebrow: string;
  title: string;
  summary: string;
  openSimulation: string;
  openRoutes: string;
  inside: string;
  pillars: string[];
  simulationLabel: string;
  simulationTitle: string;
  simulationText: string;
  routingLabel: string;
  routingTitle: string;
  routingText: string;
  explainabilityLabel: string;
  explainabilityTitle: string;
  explainabilityText: string;
}

@Component({
  selector: 'app-home-page',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './home-page.component.html',
  styleUrl: './home-page.component.scss'
})
export class HomePageComponent {
  private readonly uiLanguage = inject(UiLanguageService);

  readonly copy: Record<'uk' | 'en', HomePageCopy> = {
    uk: {
      eyebrow: 'Цифровий двійник міської маршрутизації',
      title: 'PathMind перетворює імпортовані графи міста на живу лабораторію симуляції та маршрутизації.',
      summary: 'Імпортуй граф OSM, запускай синтетичний трафік, порівнюй стратегії маршрутизації та показуй адаптивну кластеризацію в одному робочому процесі.',
      openSimulation: 'Відкрити симуляцію',
      openRoutes: 'Відкрити маршрути',
      inside: 'Що всередині',
      pillars: [
        'Живий монітор для симульованих авто на реальному імпортованому дорожньому графі.',
        'Робочий простір маршрутів для пошуку одного маршруту та порівняння Dijkstra vs A*.',
        'Візуальна вкладка кластерів для демонстрації alpha, реакції мережі та ознак трафіку.'
      ],
      simulationLabel: 'Симуляція',
      simulationTitle: 'Генеруй рухомі авто',
      simulationText: 'Обирай кількість авто, інтервал оновлення та множник швидкості. Система призначає машинам досяжні маршрути на активному графі.',
      routingLabel: 'Маршрутизація',
      routingTitle: 'Показуй рішення алгоритмів',
      routingText: 'Окремі маршрути та порівняння Dijkstra vs A* відображаються прямо на графі разом із дослідженими вузлами.',
      explainabilityLabel: 'Пояснюваність',
      explainabilityTitle: 'Роби захист візуальним',
      explainabilityText: 'Вкладка кластерів показує alpha, 3D-простір ознак, правила та поточну реакцію мережі у презентаційному форматі.'
    },
    en: {
      eyebrow: 'Urban routing digital twin',
      title: 'PathMind turns imported city graphs into a live simulation and routing lab.',
      summary: 'Import an OSM graph, launch synthetic traffic, compare routing strategies, and present adaptive clustering in one workflow.',
      openSimulation: 'Open simulation',
      openRoutes: 'Open routes',
      inside: 'What is inside',
      pillars: [
        'Live monitor for simulated vehicles moving over a real imported road graph.',
        'Route workspace for single-route search and Dijkstra vs A* comparisons.',
        'Visual cluster tab for alpha, network response, and traffic-feature presentation.'
      ],
      simulationLabel: 'Simulation',
      simulationTitle: 'Generate moving vehicles',
      simulationText: 'Pick vehicle count, update cadence, and speed multiplier. The system assigns reachable routes on the active graph.',
      routingLabel: 'Routing',
      routingTitle: 'Show algorithm decisions',
      routingText: 'Single routes and Dijkstra vs A* comparisons are rendered directly on the graph together with explored nodes.',
      explainabilityLabel: 'Explainability',
      explainabilityTitle: 'Make the defense visual',
      explainabilityText: 'The clusters tab presents alpha, 3D feature space, rule set, and current network response in a presentation-ready view.'
    }
  } as const;

  get text(): HomePageCopy {
    return this.copy[this.uiLanguage.language()];
  }
}
