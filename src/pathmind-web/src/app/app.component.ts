import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { UiLanguage, UiLanguageService } from './core/services/ui-language.service';

interface AppCopy {
  eyebrow: string;
  home: string;
  simulation: string;
  about: string;
  footer: string;
  language: string;
  ukrainian: string;
  english: string;
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent {
  private readonly uiLanguage = inject(UiLanguageService);
  readonly title = 'PathMind';
  readonly copy: Record<UiLanguage, AppCopy> = {
    uk: {
      eyebrow: 'Платформа цифрового двійника IoV',
      home: 'Головна',
      simulation: 'Симуляція',
      about: 'Про проєкт',
      footer: 'Демо PathMind: імпорт графів, жива симуляція, аналіз маршрутів і адаптивна кластеризація.',
      language: 'Мова',
      ukrainian: 'Українська',
      english: 'English'
    },
    en: {
      eyebrow: 'IoV digital twin platform',
      home: 'Home',
      simulation: 'Simulation',
      about: 'About',
      footer: 'PathMind demo: graph import, live simulation, route analysis, and adaptive clustering.',
      language: 'Language',
      ukrainian: 'Ukrainian',
      english: 'English'
    }
  } as const;

  get selectedLanguage(): UiLanguage {
    return this.uiLanguage.language();
  }

  get text(): AppCopy {
    return this.copy[this.selectedLanguage];
  }

  setLanguage(language: UiLanguage): void {
    this.uiLanguage.setLanguage(language);
  }
}
