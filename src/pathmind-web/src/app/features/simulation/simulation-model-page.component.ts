import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { forkJoin } from 'rxjs';
import { MlApiService, TgnnModelStatus } from '../../core/services/ml-api.service';
import { SimulationApiService, SimulationStatus } from '../../core/services/simulation-api.service';

@Component({
  selector: 'app-simulation-model-page',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './simulation-model-page.component.html',
  styleUrl: './simulation-model-page.component.scss'
})
export class SimulationModelPageComponent implements OnInit {
  private readonly mlApi = inject(MlApiService);
  private readonly simulationApi = inject(SimulationApiService);

  tgnnStatus: TgnnModelStatus | null = null;
  simulationStatus: SimulationStatus | null = null;
  errorMessage = '';

  readonly layers = [
    {
      title: 'Вхідне часове вікно',
      description: 'Модель бере 12 останніх станів графа і формує часовий контекст для кожного вузла дорожньої мережі.'
    },
    {
      title: 'Просторово-часовий енкодер',
      description: 'Diffusion convolution та GRU поєднують топологію графа з останньою історією трафіку, а не покладаються лише на геометрію.'
    },
    {
      title: 'Прогноз швидкості у вузлах',
      description: 'ONNX-модель прогнозує швидкість на наступний крок, а A* TGNN використовує цей прогноз як часозалежну евристику.'
    }
  ];

  readonly demoSteps = [
    {
      title: 'Накопичити історію',
      description: 'Запусти симуляцію Ірпеня і дочекайся, поки буфер назбирає 12 кроків та модель перейде у стан готовності.'
    },
    {
      title: 'Показати живий прогноз',
      description: 'Поясни, що один запуск моделі дає прогноз одразу для всіх вузлів активного графа, а не для однієї вершини чи одного маршруту.'
    },
    {
      title: 'Перейти в Routes',
      description: 'Порівняй A* і A* TGNN на тих самих вузлах та покажи, що TGNN звужує простір пошуку під поточний стан трафіку.'
    }
  ];

  readonly researchHighlights = [
    {
      value: '56-68%',
      label: 'менший простір пошуку',
      description: 'У дисертації A* з TGNN-евристикою скорочував кількість досліджених вершин без суттєвої втрати якості маршруту.'
    },
    {
      value: '0.00-0.08%',
      label: 'втрата оптимальності',
      description: 'Скорочення простору пошуку не призводило до помітного погіршення підсумкового маршруту.'
    },
    {
      value: '24%',
      label: 'краща MAE за DCRNN',
      description: 'TGNN-модель з роботи випереджала DCRNN за середньою помилкою прогнозу швидкості.'
    }
  ];

  get readinessHeadline(): string {
    if (!this.tgnnStatus?.isModelLoaded) {
      return 'TGNN-модель недоступна';
    }

    if (!this.tgnnStatus.isGraphCompatible) {
      return 'Очікується сумісний граф Ірпеня';
    }

    return this.tgnnStatus.isReady ? 'TGNN готова до маршрутизації' : 'TGNN накопичує історію';
  }

  get predictedCoveragePercent(): number {
    if (!this.tgnnStatus || this.tgnnStatus.nodeCount <= 0) {
      return 0;
    }

    return (this.tgnnStatus.predictedNodeCount / this.tgnnStatus.nodeCount) * 100;
  }

  ngOnInit(): void {
    forkJoin({
      tgnnStatus: this.mlApi.getTgnnStatus(),
      simulationStatus: this.simulationApi.getStatus()
    }).subscribe({
      next: ({ tgnnStatus, simulationStatus }) => {
        this.tgnnStatus = tgnnStatus;
        this.simulationStatus = simulationStatus;
      },
      error: () => (this.errorMessage = 'Не вдалося завантажити стан TGNN-моделі.')
    });
  }
}
