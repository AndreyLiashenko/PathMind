import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { Subscription, forkJoin, interval, switchMap } from 'rxjs';
import { AdaptiveEdgeState, AdaptiveFuzzyRule, AdaptiveRoutingStatus, FuzzyApiService } from '../../core/services/fuzzy-api.service';
import { GraphApiService, GraphData } from '../../core/services/graph-api.service';
import { SimulationApiService, SimulationStatus } from '../../core/services/simulation-api.service';
import { UiLanguageService } from '../../core/services/ui-language.service';

type Language = 'uk' | 'en';

interface TranslationCopy {
  pageLabel: string;
  pageTitle: string;
  languageLabel: string;
  languageUkLabel: string;
  languageEnLabel: string;
  rules: string;
  rulesCaption: string;
  updatedSegments: string;
  updatedSegmentsCaption: string;
  stableState: string;
  stableStateCaption: string;
  incidentState: string;
  incidentStateCaption: string;
  averageDrop: string;
  averageDropCaption: string;
  maxDelay: string;
  maxDelayCaption: string;
  featureSpaceLabel: string;
  featureSpaceTitle: string;
  pointLegend: string;
  selectedSegmentLabel: string;
  noSelectionTitle: string;
  noSelectionText: string;
  activeRulesLabel: string;
  activeRulesTitle: string;
  updatedListLabel: string;
  updatedListTitle: string;
  openInCongestion: string;
  segment: string;
  rule: string;
  weight: string;
  alpha: string;
  mu: string;
  sigma: string;
  baseSpeed: string;
  currentSpeed: string;
  speedDrop: string;
  slowdown: string;
  baseTime: string;
  currentTime: string;
  addedDelay: string;
  reactionMode: string;
  dominantRule: string;
  efficiency: string;
  load: string;
  trend: string;
  stableReaction: string;
  transitionReaction: string;
  incidentReaction: string;
  fallbackRule: string;
}

interface ProjectedLine {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
}

interface FeaturePoint3d {
  edgeId: number;
  x: number;
  y: number;
  color: string;
  isSelected: boolean;
}

interface SelectedEdgeView {
  edgeId: number;
  roadClass: string;
  dominantRuleLabel: string;
  dominantRuleColor: string;
  reactionLabel: string;
  baseSpeedKph: number;
  currentSpeedKph: number;
  speedDropKph: number;
  slowdownPercent: number;
  baseTravelTimeSeconds: number;
  currentTravelTimeSeconds: number;
  additionalDelaySeconds: number;
  lastAlpha: number;
  speedEfficiency: number;
  loadFactor: number;
  trafficTrend: number;
}

interface RecentEdgeSummary {
  edgeId: number;
  delaySeconds: number;
}

@Component({
  selector: 'app-simulation-clusters-page',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './simulation-clusters-page.component.html',
  styleUrl: './simulation-clusters-page.component.scss'
})
export class SimulationClustersPageComponent implements OnInit, OnDestroy {
  private readonly graphApi = inject(GraphApiService);
  private readonly simulationApi = inject(SimulationApiService);
  private readonly fuzzyApi = inject(FuzzyApiService);
  private readonly uiLanguage = inject(UiLanguageService);
  private readonly router = inject(Router);
  private pollSubscription?: Subscription;

  private readonly palette = ['#38bdf8', '#22c55e', '#f59e0b', '#ef4444', '#a855f7', '#14b8a6', '#f97316', '#e879f9'];
  private readonly frameEdges: ReadonlyArray<readonly [readonly [number, number, number], readonly [number, number, number]]> = [
    [[0, 0, 0], [1, 0, 0]],
    [[0, 0, 0], [0, 1, 0]],
    [[0, 0, 0], [0, 0, 1]],
    [[1, 0, 0], [1, 1, 0]],
    [[1, 0, 0], [1, 0, 1]],
    [[0, 1, 0], [1, 1, 0]],
    [[0, 1, 0], [0, 1, 1]],
    [[0, 0, 1], [1, 0, 1]],
    [[0, 0, 1], [0, 1, 1]],
    [[1, 1, 0], [1, 1, 1]],
    [[1, 0, 1], [1, 1, 1]],
    [[0, 1, 1], [1, 1, 1]]
  ];

  readonly translations: Record<Language, TranslationCopy> = {
    uk: {
      pageLabel: 'Кластери',
      pageTitle: 'Адаптивна реакція мережі',
      languageLabel: 'Мова',
      languageUkLabel: 'Українська',
      languageEnLabel: 'English',
      rules: 'Правил',
      rulesCaption: 'згенеровано автоматично',
      updatedSegments: 'Оновлено ділянок',
      updatedSegmentsCaption: 'в активному графі',
      stableState: 'Стабільний режим',
      stableStateCaption: 'низьке alpha',
      incidentState: 'Реакція на інцидент',
      incidentStateCaption: 'високе alpha',
      averageDrop: 'Сер. зниження швидкості',
      averageDropCaption: 'середня втрата швидкості на оновлених ділянках відносно базового стану',
      maxDelay: 'Найбільша затримка',
      maxDelayCaption: 'найбільший додатковий час на одній оновленій ділянці',
      featureSpaceLabel: 'Простір ознак',
      featureSpaceTitle: '3D карта режимів руху',
      pointLegend: 'Точка = ділянка дороги',
      selectedSegmentLabel: 'Вибрана ділянка',
      noSelectionTitle: 'Немає вибору',
      noSelectionText: 'Оберіть точку на графіку або ділянку зі списку.',
      activeRulesLabel: 'Активні правила',
      activeRulesTitle: 'Поточний набір правил',
      updatedListLabel: 'Ділянки',
      updatedListTitle: 'Останні оновлення',
      openInCongestion: 'Відкрити в вкладці заторів',
      segment: 'Ділянка',
      rule: 'Правило',
      weight: 'Вага',
      alpha: 'Alpha',
      mu: 'μ центр',
      sigma: 'σ ширина',
      baseSpeed: 'Базова швидкість',
      currentSpeed: 'Поточна швидкість',
      speedDrop: 'Зниження швидкості',
      slowdown: 'Сповільнення',
      baseTime: 'Базовий час',
      currentTime: 'Поточний час',
      addedDelay: 'Додаткова затримка',
      reactionMode: 'Режим реакції',
      dominantRule: 'Домінуюче правило',
      efficiency: 'Ефективність',
      load: 'Завантаженість',
      trend: 'Тренд',
      stableReaction: 'Стабільний потік',
      transitionReaction: 'Перехідний режим',
      incidentReaction: 'Реакція на інцидент',
      fallbackRule: 'Резервне правило'
    },
    en: {
      pageLabel: 'Clusters',
      pageTitle: 'Adaptive network response',
      languageLabel: 'Language',
      languageUkLabel: 'Ukrainian',
      languageEnLabel: 'English',
      rules: 'Rules',
      rulesCaption: 'auto-generated',
      updatedSegments: 'Updated segments',
      updatedSegmentsCaption: 'in active graph',
      stableState: 'Stable state',
      stableStateCaption: 'low alpha',
      incidentState: 'Incident response',
      incidentStateCaption: 'high alpha',
      averageDrop: 'Avg speed drop',
      averageDropCaption: 'average speed loss on updated segments against baseline',
      maxDelay: 'Max delay',
      maxDelayCaption: 'largest added travel time on a single updated segment',
      featureSpaceLabel: 'Feature space',
      featureSpaceTitle: '3D traffic-state map',
      pointLegend: 'Point = road segment',
      selectedSegmentLabel: 'Selected segment',
      noSelectionTitle: 'Nothing selected',
      noSelectionText: 'Pick a point on the plot or a segment from the list.',
      activeRulesLabel: 'Rules',
      activeRulesTitle: 'Current rule set',
      updatedListLabel: 'Segments',
      updatedListTitle: 'Recent updates',
      openInCongestion: 'Open in congestion tab',
      segment: 'Segment',
      rule: 'Rule',
      weight: 'Weight',
      alpha: 'Alpha',
      mu: 'μ center',
      sigma: 'σ spread',
      baseSpeed: 'Base speed',
      currentSpeed: 'Current speed',
      speedDrop: 'Speed drop',
      slowdown: 'Slowdown',
      baseTime: 'Base time',
      currentTime: 'Current time',
      addedDelay: 'Added delay',
      reactionMode: 'Reaction mode',
      dominantRule: 'Dominant rule',
      efficiency: 'Efficiency',
      load: 'Load',
      trend: 'Trend',
      stableReaction: 'Stable flow',
      transitionReaction: 'Transition mode',
      incidentReaction: 'Incident response',
      fallbackRule: 'Fallback rule'
    }
  } as const;

  graph: GraphData | null = null;
  simulationStatus: SimulationStatus | null = null;
  fuzzyStatus: AdaptiveRoutingStatus | null = null;
  errorMessage = '';
  selectedEdgeId: number | null = null;

  ngOnInit(): void {
    this.reload();
    this.pollSubscription = interval(1200)
      .pipe(
        switchMap(() =>
          forkJoin({
            simulation: this.simulationApi.getStatus(),
            fuzzy: this.fuzzyApi.getStatus(400)
          })))
      .subscribe({
        next: ({ simulation, fuzzy }) => {
          this.simulationStatus = simulation;
          this.fuzzyStatus = fuzzy;
          this.syncSelection();
        },
        error: () => undefined
      });
  }

  ngOnDestroy(): void {
    this.pollSubscription?.unsubscribe();
  }

  get copy(): TranslationCopy {
    return this.translations[this.uiLanguage.language()];
  }

  get rules(): AdaptiveFuzzyRule[] {
    return this.fuzzyStatus?.rules ?? [];
  }

  get adaptiveEdges(): AdaptiveEdgeState[] {
    return this.fuzzyStatus?.edges ?? [];
  }

  get stableModeEdgeCount(): number {
    return this.adaptiveEdges.filter((edge) => edge.lastAlpha <= 0.25).length;
  }

  get incidentModeEdgeCount(): number {
    return this.adaptiveEdges.filter((edge) => edge.lastAlpha >= 0.75).length;
  }

  get averageSpeedDropKph(): number {
    return this.average(this.adaptiveEdges.map((edge) => Math.max(0, edge.baseSpeedKph - edge.currentSpeedKph)));
  }

  get maxAdditionalDelaySeconds(): number {
    return this.adaptiveEdges.reduce((max, edge) => Math.max(max, this.getAdditionalDelaySeconds(edge)), 0);
  }

  get featureSpaceLines(): ProjectedLine[] {
    return this.frameEdges.map(([start, end]) => {
      const from = this.projectCubePoint(start[0], start[1], start[2]);
      const to = this.projectCubePoint(end[0], end[1], end[2]);
      return { x1: from.x, y1: from.y, x2: to.x, y2: to.y };
    });
  }

  get featurePoints3d(): FeaturePoint3d[] {
    return this.adaptiveEdges.map((edge) => {
      const point = this.projectFeaturePoint(edge.speedEfficiency, edge.loadFactor, edge.trafficTrend);
      return {
        edgeId: edge.edgeId,
        x: point.x,
        y: point.y,
        color: this.resolveDominantColor(edge),
        isSelected: edge.edgeId === this.selectedEdgeView?.edgeId
      };
    });
  }

  get selectedEdgeView(): SelectedEdgeView | null {
    const edge = this.selectedEdge;
    if (!edge) {
      return null;
    }

    const graphEdge = this.graph?.edges.find((candidate) => candidate.id === edge.edgeId);
    const dominantRule = this.resolveDominantRule(edge);
    const baseTravelTimeSeconds = graphEdge?.travelTimeSeconds ?? 0;
    const additionalDelaySeconds = Math.max(0, edge.currentTravelTimeSeconds - baseTravelTimeSeconds);
    const slowdownPercent = baseTravelTimeSeconds <= 0
      ? 0
      : ((edge.currentTravelTimeSeconds - baseTravelTimeSeconds) / baseTravelTimeSeconds) * 100;

    return {
      edgeId: edge.edgeId,
      roadClass: graphEdge?.roadClass ?? 'road',
      dominantRuleLabel: dominantRule ? `${this.copy.rule} ${dominantRule.ruleId}` : this.copy.fallbackRule,
      dominantRuleColor: dominantRule ? this.resolveRuleColor(dominantRule.ruleId) : '#94a3b8',
      reactionLabel: this.describeReaction(edge.lastAlpha),
      baseSpeedKph: edge.baseSpeedKph,
      currentSpeedKph: edge.currentSpeedKph,
      speedDropKph: Math.max(0, edge.baseSpeedKph - edge.currentSpeedKph),
      slowdownPercent,
      baseTravelTimeSeconds,
      currentTravelTimeSeconds: edge.currentTravelTimeSeconds,
      additionalDelaySeconds,
      lastAlpha: edge.lastAlpha,
      speedEfficiency: edge.speedEfficiency,
      loadFactor: edge.loadFactor,
      trafficTrend: edge.trafficTrend
    };
  }

  get recentEdgeSummaries(): RecentEdgeSummary[] {
    return [...this.adaptiveEdges]
      .sort((left, right) => Date.parse(right.updatedAtUtc) - Date.parse(left.updatedAtUtc))
      .slice(0, 16)
      .map((edge) => ({
        edgeId: edge.edgeId,
        delaySeconds: this.getAdditionalDelaySeconds(edge)
      }));
  }

  formatVector(values: number[]): string {
    return values.map((value) => this.formatDecimal(value)).join(' / ');
  }

  selectEdge(edgeId: number): void {
    this.selectedEdgeId = edgeId;
  }

  openSelectedEdgeInCongestion(): void {
    if (!this.selectedEdgeView) {
      return;
    }

    this.router.navigate(['/simulation/congestion'], {
      queryParams: { edgeId: this.selectedEdgeView.edgeId }
    });
  }

  trackRule(_: number, rule: AdaptiveFuzzyRule): number {
    return rule.ruleId;
  }

  trackFeaturePoint(_: number, point: FeaturePoint3d): number {
    return point.edgeId;
  }

  trackRecentEdge(_: number, edge: RecentEdgeSummary): number {
    return edge.edgeId;
  }

  resolveRuleColor(ruleId: number): string {
    return this.palette[(ruleId - 1) % this.palette.length];
  }

  private get selectedEdge(): AdaptiveEdgeState | null {
    if (!this.selectedEdgeId) {
      return this.adaptiveEdges[0] ?? null;
    }

    return this.adaptiveEdges.find((edge) => edge.edgeId === this.selectedEdgeId) ?? this.adaptiveEdges[0] ?? null;
  }

  private reload(): void {
    forkJoin({
      graph: this.graphApi.getGraph(),
      simulation: this.simulationApi.getStatus(),
      fuzzy: this.fuzzyApi.getStatus(400)
    }).subscribe({
      next: ({ graph, simulation, fuzzy }) => {
        this.graph = graph;
        this.simulationStatus = simulation;
        this.fuzzyStatus = fuzzy;
        this.syncSelection();
      },
      error: () => (this.errorMessage = 'Failed to load adaptive routing data.')
    });
  }

  private projectFeaturePoint(speedEfficiency: number, loadFactor: number, trafficTrend: number): { x: number; y: number } {
    return this.projectCubePoint(
      this.normalize(speedEfficiency, 0, 1),
      this.normalize(loadFactor, 0, 1),
      this.normalize(trafficTrend, -1, 1));
  }

  private projectCubePoint(x: number, y: number, z: number): { x: number; y: number } {
    const centeredX = x - 0.5;
    const centeredY = y - 0.5;
    const centeredZ = z - 0.5;

    return {
      x: 220 + ((centeredX - centeredZ) * 180),
      y: 180 - (centeredY * 140) + ((centeredX + centeredZ) * 55)
    };
  }

  private resolveDominantRule(edge: AdaptiveEdgeState): AdaptiveFuzzyRule | null {
    return this.rules.reduce<AdaptiveFuzzyRule | null>((best, rule) => {
      if (!best) {
        return rule;
      }

      const bestMembership = this.computeMembership(edge, best);
      const currentMembership = this.computeMembership(edge, rule);
      return currentMembership > bestMembership ? rule : best;
    }, null);
  }

  private resolveDominantColor(edge: AdaptiveEdgeState): string {
    const dominantRule = this.resolveDominantRule(edge);
    return dominantRule ? this.resolveRuleColor(dominantRule.ruleId) : '#94a3b8';
  }

  private computeMembership(edge: AdaptiveEdgeState, rule: AdaptiveFuzzyRule): number {
    const features = [edge.speedEfficiency, edge.loadFactor, edge.trafficTrend];
    const weights = this.fuzzyStatus?.featureWeights?.length === features.length
      ? this.fuzzyStatus.featureWeights
      : [1, 1, 2.5];
    let exponent = 0;

    for (let index = 0; index < features.length; index++) {
      const sigma = Math.max(rule.sigma[index] ?? 0.01, 0.01);
      const diff = (features[index] - (rule.center[index] ?? 0)) * (weights[index] ?? 1);
      exponent += Math.pow(diff / sigma, 2);
    }

    return Math.exp(-0.5 * exponent);
  }

  private syncSelection(): void {
    if (this.adaptiveEdges.length === 0) {
      this.selectedEdgeId = null;
      return;
    }

    if (!this.selectedEdgeId || !this.adaptiveEdges.some((edge) => edge.edgeId === this.selectedEdgeId)) {
      this.selectedEdgeId = this.adaptiveEdges[0].edgeId;
    }
  }

  private average(values: number[]): number {
    return values.length === 0 ? 0 : values.reduce((sum, value) => sum + value, 0) / values.length;
  }

  private formatDecimal(value: number): string {
    return new Intl.NumberFormat(this.uiLanguage.language() === 'uk' ? 'uk-UA' : 'en-US', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    }).format(value);
  }

  private normalize(value: number, min: number, max: number): number {
    if (max - min <= 1e-9) {
      return 0.5;
    }

    return Math.max(0, Math.min(1, (value - min) / (max - min)));
  }

  private getAdditionalDelaySeconds(edge: AdaptiveEdgeState): number {
    const graphEdge = this.graph?.edges.find((candidate) => candidate.id === edge.edgeId);
    const baseTravelTimeSeconds = graphEdge?.travelTimeSeconds ?? 0;
    if (baseTravelTimeSeconds <= 0) {
      return 0;
    }

    return Math.max(0, edge.currentTravelTimeSeconds - baseTravelTimeSeconds);
  }

  private describeReaction(alpha: number): string {
    if (alpha >= 0.75) {
      return this.copy.incidentReaction;
    }

    if (alpha <= 0.25) {
      return this.copy.stableReaction;
    }

    return this.copy.transitionReaction;
  }
}
