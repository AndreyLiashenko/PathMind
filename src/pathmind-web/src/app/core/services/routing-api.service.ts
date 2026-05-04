import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export enum RoutingMethod {
  Dijkstra = 0,
  AStar = 1,
  AStarTgnn = 2
}

export enum HeuristicType {
  None = 0,
  Euclidean = 1,
  Haversine = 2,
  Tgnn = 3
}

export interface RouteResult {
  source: number;
  target: number;
  algorithm: RoutingMethod;
  heuristic: HeuristicType;
  path: number[];
  totalDistanceMeters: number;
  totalEtaSeconds: number;
  nodesExplored: number;
  exploredNodeIds: number[];
  searchTimeMs: number;
}

export interface RouteComparisonResult {
  dijkstra: RouteResult;
  aStar: RouteResult;
  aStarTgnn: RouteResult;
  aStarNodeReductionPercent: number;
  aStarSearchTimeReductionPercent: number;
  aStarTgnnNodeReductionPercent: number;
  aStarTgnnSearchTimeReductionPercent: number;
}

@Injectable({ providedIn: 'root' })
export class RoutingApiService {
  private readonly http = inject(HttpClient);

  findRoute(request: {
    source: number;
    target: number;
    algorithm: RoutingMethod;
    heuristic: HeuristicType;
  }): Observable<RouteResult> {
    return this.http.post<RouteResult>('/api/routing/find', request);
  }

  compareRoutes(request: {
    source: number;
    target: number;
    algorithm: RoutingMethod;
    heuristic: HeuristicType;
  }): Observable<RouteComparisonResult> {
    return this.http.post<RouteComparisonResult>('/api/routing/compare', request);
  }
}
