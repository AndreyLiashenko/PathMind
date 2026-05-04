import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface PredictedEdgeState {
  edgeId: number;
  baseSpeedKph: number;
  seedSpeedKph: number;
  predictedSpeedKph: number;
  predictedTravelTimeSeconds: number;
  predictedAtUtc: string;
}

export interface MlModelStatus {
  isModelLoaded: boolean;
  modelPath: string;
  metadataPath: string;
  featureNames: string[];
  edges: PredictedEdgeState[];
}

export interface TgnnModelStatus {
  isModelLoaded: boolean;
  isGraphCompatible: boolean;
  isReady: boolean;
  modelPath: string;
  metadataPath: string;
  expectedGraphName: string;
  windowSize: number;
  bufferedTimesteps: number;
  nodeCount: number;
  lastProcessedTick: number;
  lastObservationAtUtc: string | null;
  forecastStepSeconds: number;
  cachedTimeStepCount: number;
  lastCachedTimeStep: number;
  featureNames: string[];
  predictedNodeCount: number;
}

@Injectable({ providedIn: 'root' })
export class MlApiService {
  private readonly http = inject(HttpClient);

  getStatus(limit = 12): Observable<MlModelStatus> {
    return this.http.get<MlModelStatus>(`/api/ml/status?limit=${limit}`);
  }

  getTgnnStatus(): Observable<TgnnModelStatus> {
    return this.http.get<TgnnModelStatus>('/api/ml/tgnn/status');
  }
}
