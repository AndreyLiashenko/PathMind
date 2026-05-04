import { Injectable, signal } from '@angular/core';

export type UiLanguage = 'uk' | 'en';

@Injectable({ providedIn: 'root' })
export class UiLanguageService {
  private readonly storageKey = 'pathmind-ui-language';
  readonly language = signal<UiLanguage>(this.getInitialLanguage());

  setLanguage(language: UiLanguage): void {
    this.language.set(language);
    localStorage.setItem(this.storageKey, language);
  }

  private getInitialLanguage(): UiLanguage {
    const savedLanguage = localStorage.getItem(this.storageKey);
    return savedLanguage === 'en' ? 'en' : 'uk';
  }
}
