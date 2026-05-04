import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface GraphNode {
  id: number;
  name: string;
  latitude: number;
  longitude: number;
}

export interface GraphEdge {
  id: number;
  sourceId: number;
  targetId: number;
  lengthMeters: number;
  speedKph: number;
  travelTimeSeconds: number;
  roadClass: string;
}

export interface GraphData {
  graphName: string;
  nodes: GraphNode[];
  edges: GraphEdge[];
}

export interface GraphStats {
  graphName: string;
  nodeCount: number;
  edgeCount: number;
  minSpeedKph: number;
  maxSpeedKph: number;
  averageSpeedKph: number;
}

export interface AvailableGraph {
  name: string;
  displayName: string;
  description: string;
  nodeCount: number;
  edgeCount: number;
  isActive: boolean;
}

export interface LoadedGraph {
  graphName: string;
  displayName: string;
  nodeCount: number;
  edgeCount: number;
}

export interface ImportedGraph {
  graphName: string;
  displayName: string;
  description: string;
  nodeCount: number;
  edgeCount: number;
  isActive: boolean;
}

@Injectable({ providedIn: 'root' })
export class GraphApiService {
  private readonly http = inject(HttpClient);

  getGraph(): Observable<GraphData> {
    return this.http.get<GraphData>('/api/graph');
  }

  getGraphStats(): Observable<GraphStats> {
    return this.http.get<GraphStats>('/api/graph/stats');
  }

  getAvailableGraphs(): Observable<AvailableGraph[]> {
    return this.http.get<AvailableGraph[]>('/api/graph/available');
  }

  loadGraph(graphName: string): Observable<LoadedGraph> {
    return this.http.post<LoadedGraph>(`/api/graph/load/${graphName}`, {});
  }

  importGraph(request: {
    file: File;
    graphName?: string;
    displayName?: string;
    description?: string;
    activateAfterImport?: boolean;
  }): Observable<ImportedGraph> {
    const formData = new FormData();
    formData.append('file', request.file);
    if (request.graphName?.trim()) {
      formData.append('graphName', request.graphName.trim());
    }
    if (request.displayName?.trim()) {
      formData.append('displayName', request.displayName.trim());
    }
    if (request.description?.trim()) {
      formData.append('description', request.description.trim());
    }
    formData.append('activateAfterImport', String(request.activateAfterImport ?? true));

    return this.http.post<ImportedGraph>('/api/graph/import', formData);
  }
}
