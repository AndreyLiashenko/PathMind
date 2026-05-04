import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface AdaptiveEdgeState {
  edgeId: number;
  baseSpeedKph: number;
  currentSpeedKph: number;
  currentTravelTimeSeconds: number;
  lastAlpha: number;
  updatedAtUtc: string;
  speedEfficiency: number;
  loadFactor: number;
  trafficTrend: number;
}

export interface AdaptiveFuzzyRule {
  ruleId: number;
  center: number[];
  sigma: number[];
  alpha: number;
  weight: number;
}

export interface AdaptiveRoutingStatus {
  hasRules: boolean;
  ruleCount: number;
  featureWeights: number[];
  updatedEdgeCount: number;
  edges: AdaptiveEdgeState[];
  rules: AdaptiveFuzzyRule[];
}

@Injectable({ providedIn: 'root' })
export class FuzzyApiService {
  private readonly http = inject(HttpClient);

  getStatus(limit = 200): Observable<AdaptiveRoutingStatus> {
    const params = new HttpParams().set('limit', limit);
    return this.http.get<AdaptiveRoutingStatus>('/api/fuzzy/status', { params });
  }
}
