import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface SimulationVehicle {
  vehicleId: number;
  sourceId: number;
  targetId: number;
  currentNodeId: number;
  currentEdgeId: number | null;
  edgeProgressPercent: number;
  latitude: number;
  longitude: number;
  isCompleted: boolean;
}

export interface SimulationStatus {
  isRunning: boolean;
  graphName: string;
  vehicleCount: number;
  completedVehicleCount: number;
  tickCount: number;
  elapsedSimulationSeconds: number;
  tickIntervalMs: number;
  speedMultiplier: number;
  vehicles: SimulationVehicle[];
}

export interface SimulationStartRequest {
  vehicleCount: number;
  tickIntervalMs: number;
  speedMultiplier: number;
  randomSeed: number;
}

@Injectable({ providedIn: 'root' })
export class SimulationApiService {
  private readonly http = inject(HttpClient);

  start(request: SimulationStartRequest): Observable<SimulationStatus> {
    return this.http.post<SimulationStatus>('/api/simulation/start', request);
  }

  stop(): Observable<SimulationStatus> {
    return this.http.post<SimulationStatus>('/api/simulation/stop', {});
  }

  getStatus(): Observable<SimulationStatus> {
    return this.http.get<SimulationStatus>('/api/simulation/status');
  }
}
