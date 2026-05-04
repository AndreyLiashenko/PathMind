import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription, forkJoin, interval, switchMap } from 'rxjs';
import { GraphApiService, GraphData, GraphEdge, GraphNode } from '../../core/services/graph-api.service';
import { SimulationApiService, SimulationStatus } from '../../core/services/simulation-api.service';
import { UiLanguageService } from '../../core/services/ui-language.service';
import { MapEdgeStatus, MapLegendItem, TrafficMapComponent } from '../dashboard/traffic-map.component';

interface CongestionSummary {
  label: string;
  color: string;
  edgeCount: number;
}

interface CongestionCopy {
  trafficPressureMap: string;
  congestionByEdge: string;
  congestionIntro: string;
  congestionMap: string;
  selectedEdge: string;
  clear: string;
  vehiclesOnEdge: string;
  relativeLoad: string;
  length: string;
  speed: string;
  clickHint: string;
  simulatedVehicles: string;
  ticks: string;
  liveSnapshot: string;
  failedToLoad: string;
  freeFlow: string;
  growingTraffic: string;
  heavyTraffic: string;
  trafficJam: string;
}

interface SelectedCongestionEdge {
  edge: GraphEdge;
  source: GraphNode;
  target: GraphNode;
  vehicleCount: number;
  normalizedLoad: number;
  congestionLabel: string;
  color: string;
}

@Component({
  selector: 'app-simulation-congestion-page',
  standalone: true,
  imports: [CommonModule, TrafficMapComponent],
  templateUrl: './simulation-congestion-page.component.html',
  styleUrl: './simulation-congestion-page.component.scss'
})
export class SimulationCongestionPageComponent implements OnInit, OnDestroy {
  private readonly graphApi = inject(GraphApiService);
  private readonly simulationApi = inject(SimulationApiService);
  private readonly uiLanguage = inject(UiLanguageService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private pollSubscription?: Subscription;
  private queryParamsSubscription?: Subscription;

  readonly copy: Record<'uk' | 'en', CongestionCopy> = {
    uk: {
      trafficPressureMap: 'Мапа навантаження',
      congestionByEdge: 'Затори по ребрах',
      congestionIntro: 'Колір ребра показує, скільки симульованих авто зараз займають цю ділянку. Червоні ребра — найзавантаженіші зараз.',
      congestionMap: 'Мапа заторів',
      selectedEdge: 'Вибране ребро',
      clear: 'Очистити',
      vehiclesOnEdge: 'Авто на ребрі',
      relativeLoad: 'Відносне навантаження',
      length: 'Довжина',
      speed: 'Швидкість',
      clickHint: 'Натисніть на ділянку дороги на мапі, щоб переглянути її поточне навантаження.',
      simulatedVehicles: 'симульованих авто',
      ticks: 'тіків',
      liveSnapshot: 'живе фарбування ребер з поточного стану симуляції',
      failedToLoad: 'Не вдалося завантажити дані для вкладки заторів.',
      freeFlow: 'Вільний рух',
      growingTraffic: 'Зростання трафіку',
      heavyTraffic: 'Щільний рух',
      trafficJam: 'Затор'
    },
    en: {
      trafficPressureMap: 'Traffic pressure map',
      congestionByEdge: 'Congestion by edge',
      congestionIntro: 'Edge color shows how many simulated vehicles are currently occupying the segment. Red edges are the busiest right now.',
      congestionMap: 'Congestion map',
      selectedEdge: 'Selected edge',
      clear: 'Clear',
      vehiclesOnEdge: 'Vehicles on edge',
      relativeLoad: 'Relative load',
      length: 'Length',
      speed: 'Speed',
      clickHint: 'Click any road segment on the map to inspect its current traffic pressure.',
      simulatedVehicles: 'simulated vehicles',
      ticks: 'ticks',
      liveSnapshot: 'live edge coloring from the current simulation snapshot',
      failedToLoad: 'Failed to load congestion view data.',
      freeFlow: 'Free flow',
      growingTraffic: 'Growing traffic',
      heavyTraffic: 'Heavy traffic',
      trafficJam: 'Traffic jam'
    }
  };

  graph: GraphData | null = null;
  status: SimulationStatus | null = null;
  selectedEdgeId: number | null = null;
  errorMessage = '';

  get text(): CongestionCopy {
    return this.copy[this.uiLanguage.language()];
  }

  get edgeLegendItems(): MapLegendItem[] {
    return [
      { label: this.text.freeFlow, color: '#22c55e' },
      { label: this.text.growingTraffic, color: '#facc15' },
      { label: this.text.heavyTraffic, color: '#fb923c' },
      { label: this.text.trafficJam, color: '#ef4444' }
    ];
  }

  ngOnInit(): void {
    this.reload();
    this.queryParamsSubscription = this.route.queryParamMap.subscribe((params) => {
      const edgeId = Number(params.get('edgeId'));
      this.selectedEdgeId = Number.isFinite(edgeId) && edgeId > 0 ? edgeId : null;
    });
    this.pollSubscription = interval(1000)
      .pipe(switchMap(() => this.simulationApi.getStatus()))
      .subscribe({
        next: (status) => (this.status = status),
        error: () => undefined
      });
  }

  ngOnDestroy(): void {
    this.pollSubscription?.unsubscribe();
    this.queryParamsSubscription?.unsubscribe();
  }

  get edgeStatuses(): MapEdgeStatus[] {
    if (!this.graph) {
      return [];
    }

    const vehiclesByEdge = this.getVehiclesByEdge();
    const maxVehiclesOnEdge = Math.max(1, ...vehiclesByEdge.values(), 1);

    return this.graph.edges.map((edge) => {
      const vehicleCount = vehiclesByEdge.get(edge.id) ?? 0;
      const normalizedLoad = vehicleCount / maxVehiclesOnEdge;
      const congestion = this.resolveCongestion(normalizedLoad);

      return {
        edgeId: edge.id,
        color: congestion.color,
        opacity: congestion.opacity,
        width: congestion.width
      };
    });
  }

  get congestionSummaries(): CongestionSummary[] {
    if (!this.graph) {
      return this.edgeLegendItems.map((item) => ({ label: item.label, color: item.color, edgeCount: 0 }));
    }

    const counts = new Map(this.edgeLegendItems.map((item) => [item.label, 0]));
    const vehiclesByEdge = this.getVehiclesByEdge();
    const maxVehiclesOnEdge = Math.max(1, ...vehiclesByEdge.values(), 1);

    for (const edge of this.graph.edges) {
      const vehicleCount = vehiclesByEdge.get(edge.id) ?? 0;
      const normalizedLoad = vehicleCount / maxVehiclesOnEdge;
      const congestion = this.resolveCongestion(normalizedLoad);
      counts.set(congestion.label, (counts.get(congestion.label) ?? 0) + 1);
    }

    return this.edgeLegendItems.map((item) => ({
      label: item.label,
      color: item.color,
      edgeCount: counts.get(item.label) ?? 0
    }));
  }

  get selectedEdge(): SelectedCongestionEdge | null {
    if (!this.graph || this.selectedEdgeId === null) {
      return null;
    }

    const edge = this.graph.edges.find((candidate) => candidate.id === this.selectedEdgeId);
    if (!edge) {
      return null;
    }

    const source = this.graph.nodes.find((node) => node.id === edge.sourceId);
    const target = this.graph.nodes.find((node) => node.id === edge.targetId);
    if (!source || !target) {
      return null;
    }

    const vehiclesByEdge = this.getVehiclesByEdge();
    const maxVehiclesOnEdge = Math.max(1, ...vehiclesByEdge.values(), 1);
    const vehicleCount = vehiclesByEdge.get(edge.id) ?? 0;
    const normalizedLoad = vehicleCount / maxVehiclesOnEdge;
    const congestion = this.resolveCongestion(normalizedLoad);

    return {
      edge,
      source,
      target,
      vehicleCount,
      normalizedLoad,
      congestionLabel: congestion.label,
      color: congestion.color
    };
  }

  onEdgeSelected(edgeId: number | null): void {
    this.selectedEdgeId = edgeId;
    this.syncEdgeQueryParam(edgeId);
  }

  clearSelectedEdge(): void {
    this.selectedEdgeId = null;
    this.syncEdgeQueryParam(null);
  }

  private reload(): void {
    forkJoin({
      graph: this.graphApi.getGraph(),
      status: this.simulationApi.getStatus()
    }).subscribe({
      next: ({ graph, status }) => {
        this.graph = graph;
        this.status = status;
      },
      error: () => (this.errorMessage = this.text.failedToLoad)
    });
  }

  private getVehiclesByEdge(): Map<number, number> {
    const vehiclesByEdge = new Map<number, number>();
    for (const vehicle of this.status?.vehicles ?? []) {
      if (vehicle.currentEdgeId === null) {
        continue;
      }

      vehiclesByEdge.set(vehicle.currentEdgeId, (vehiclesByEdge.get(vehicle.currentEdgeId) ?? 0) + 1);
    }

    return vehiclesByEdge;
  }

  private resolveCongestion(normalizedLoad: number): { label: string; color: string; width: number; opacity: number } {
    if (normalizedLoad >= 0.75) {
      return { label: this.text.trafficJam, color: '#ef4444', width: 5.8, opacity: 0.95 };
    }

    if (normalizedLoad >= 0.4) {
      return { label: this.text.heavyTraffic, color: '#fb923c', width: 4.8, opacity: 0.88 };
    }

    if (normalizedLoad > 0) {
      return { label: this.text.growingTraffic, color: '#facc15', width: 3.8, opacity: 0.72 };
    }

    return { label: this.text.freeFlow, color: '#22c55e', width: 2.8, opacity: 0.62 };
  }

  private syncEdgeQueryParam(edgeId: number | null): void {
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { edgeId: edgeId ?? null },
      queryParamsHandling: 'merge',
      replaceUrl: true
    });
  }
}
