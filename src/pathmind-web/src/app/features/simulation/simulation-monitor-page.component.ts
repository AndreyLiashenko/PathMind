import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable, forkJoin, interval, of, Subscription, switchMap } from 'rxjs';
import { AvailableGraph, GraphApiService, GraphData, GraphStats } from '../../core/services/graph-api.service';
import { SimulationApiService, SimulationStatus, SimulationVehicle } from '../../core/services/simulation-api.service';
import { MapVehicleMarker, TrafficMapComponent } from '../dashboard/traffic-map.component';

@Component({
  selector: 'app-simulation-monitor-page',
  standalone: true,
  imports: [CommonModule, FormsModule, TrafficMapComponent],
  templateUrl: './simulation-monitor-page.component.html',
  styleUrl: './simulation-monitor-page.component.scss'
})
export class SimulationMonitorPageComponent implements OnInit, OnDestroy {
  private readonly graphApi = inject(GraphApiService);
  private readonly simulationApi = inject(SimulationApiService);
  private pollSubscription?: Subscription;

  availableGraphs: AvailableGraph[] = [];
  graph: GraphData | null = null;
  stats: GraphStats | null = null;
  status: SimulationStatus | null = null;
  selectedGraphName = '';
  vehicleCount = 80;
  tickIntervalMs = 500;
  speedMultiplier = 6;
  randomSeed = 42;
  isBusy = true;
  errorMessage = '';

  ngOnInit(): void {
    this.reloadContext();
    this.pollSubscription = interval(800)
      .pipe(switchMap(() => this.simulationApi.getStatus()))
      .subscribe({
        next: (status) => (this.status = status),
        error: () => undefined
      });
  }

  ngOnDestroy(): void {
    this.pollSubscription?.unsubscribe();
  }

  get vehicleMarkers(): MapVehicleMarker[] {
    if (!this.status) {
      return [];
    }

    return this.status.vehicles
      .map((vehicle) => this.toVehicleMarker(vehicle))
      .filter((vehicle): vehicle is MapVehicleMarker => vehicle !== null);
  }

  get isSimulationRunning(): boolean {
    return this.status?.isRunning ?? false;
  }

  get startButtonLabel(): string {
    if (this.isBusy && !this.isSimulationRunning) {
      return 'Starting simulation...';
    }

    return this.isSimulationRunning ? 'Simulation running' : 'Start simulation';
  }

  refreshStatus(): void {
    this.simulationApi.getStatus().subscribe({
      next: (status) => (this.status = status),
      error: () => (this.errorMessage = 'Failed to refresh simulation status.')
    });
  }

  onGraphChanged(): void {
    if (!this.selectedGraphName) {
      return;
    }

    this.graphApi.loadGraph(this.selectedGraphName).subscribe({
      next: () => this.reloadContext(),
      error: () => (this.errorMessage = 'Failed to load the selected graph for simulation.')
    });
  }

  startSimulation(): void {
    if (!this.selectedGraphName) {
      return;
    }

    if (this.isSimulationRunning) {
      this.errorMessage = 'Simulation is already running. Stop it before starting a new one.';
      return;
    }

    this.isBusy = true;
    this.errorMessage = '';

    const activateGraph$: Observable<unknown> =
      this.selectedGraphName === this.stats?.graphName
        ? of(null)
        : this.graphApi.loadGraph(this.selectedGraphName);

    activateGraph$
      .pipe(
        switchMap(() =>
          this.simulationApi.start({
            vehicleCount: this.vehicleCount,
            tickIntervalMs: this.tickIntervalMs,
            speedMultiplier: this.speedMultiplier,
            randomSeed: this.randomSeed
          })
        )
      )
      .subscribe({
        next: (status: SimulationStatus) => {
          this.status = status;
          this.reloadContext();
        },
        error: (error: { error?: { detail?: string } }) => {
          this.errorMessage = error.error?.detail ?? 'Failed to start simulation.';
          this.isBusy = false;
        }
      });
  }

  stopSimulation(): void {
    if (!this.isSimulationRunning) {
      return;
    }

    this.isBusy = true;
    this.errorMessage = '';

    this.simulationApi.stop().subscribe({
      next: (status) => {
        this.status = status;
        this.isBusy = false;
      },
      error: () => {
        this.errorMessage = 'Failed to stop simulation.';
        this.isBusy = false;
      }
    });
  }

  private reloadContext(): void {
    this.isBusy = true;
    this.errorMessage = '';

    forkJoin({
      graphs: this.graphApi.getAvailableGraphs(),
      graph: this.graphApi.getGraph(),
      stats: this.graphApi.getGraphStats(),
      status: this.simulationApi.getStatus()
    }).subscribe({
      next: ({ graphs, graph, stats, status }) => {
        this.availableGraphs = graphs;
        this.graph = graph;
        this.stats = stats;
        this.status = status;
        this.selectedGraphName = stats.graphName;
        this.isBusy = false;
      },
      error: () => {
        this.errorMessage = 'Failed to load simulation monitor data.';
        this.isBusy = false;
      }
    });
  }

  private toVehicleMarker(vehicle: SimulationVehicle): MapVehicleMarker | null {
    return {
      id: vehicle.vehicleId,
      latitude: vehicle.latitude,
      longitude: vehicle.longitude,
      isCompleted: vehicle.isCompleted,
      label: `Vehicle ${vehicle.vehicleId}`
    };
  }
}
