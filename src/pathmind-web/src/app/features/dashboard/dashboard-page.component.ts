import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import {
  AvailableGraph,
  GraphApiService,
  GraphData,
  GraphEdge,
  ImportedGraph,
  GraphNode,
  GraphStats
} from '../../core/services/graph-api.service';
import {
  HeuristicType,
  RouteComparisonResult,
  RouteResult,
  RoutingApiService,
  RoutingMethod
} from '../../core/services/routing-api.service';
import { MapRouteOverlay, TrafficMapComponent } from './traffic-map.component';

interface SelectedEdgeDetails {
  edge: GraphEdge;
  source: GraphNode;
  target: GraphNode;
  roadClassLabel: string;
  isOnHighlightedRoute: boolean;
}

@Component({
  selector: 'app-dashboard-page',
  standalone: true,
  imports: [CommonModule, FormsModule, TrafficMapComponent],
  templateUrl: './dashboard-page.component.html',
  styleUrl: './dashboard-page.component.scss'
})
export class DashboardPageComponent implements OnInit {
  private readonly graphApi = inject(GraphApiService);
  private readonly routingApi = inject(RoutingApiService);

  readonly algorithms = [
    { label: 'Dijkstra', value: RoutingMethod.Dijkstra },
    { label: 'A*', value: RoutingMethod.AStar },
    { label: 'A* TGNN', value: RoutingMethod.AStarTgnn }
  ];

  readonly heuristics = [
    { label: 'Euclidean', value: HeuristicType.Euclidean },
    { label: 'Haversine', value: HeuristicType.Haversine }
  ];

  availableGraphs: AvailableGraph[] = [];
  graph: GraphData | null = null;
  stats: GraphStats | null = null;
  selectedGraphName = '';
  sourceNodeId = 0;
  targetNodeId = 0;
  selectedAlgorithm = RoutingMethod.Dijkstra;
  selectedHeuristic = HeuristicType.Euclidean;
  routeResult: RouteResult | null = null;
  comparisonResult: RouteComparisonResult | null = null;
  selectedEdgeId: number | null = null;
  errorMessage = '';
  importSuccessMessage = '';
  importFileName = '';
  importGraphName = '';
  importDisplayName = '';
  importDescription = '';
  activateImportedGraph = true;
  isLoading = true;
  isImportingGraph = false;
  isSubmittingRoute = false;
  private importFile: File | null = null;

  ngOnInit(): void {
    this.reloadGraphContext();
  }

  get routeOverlays(): MapRouteOverlay[] {
    if (this.routeResult) {
      return [
        {
          id: 'primary-route',
          label: `${this.getAlgorithmLabel(this.routeResult.algorithm)} route`,
          path: this.routeResult.path,
          color: this.routeResult.algorithm === RoutingMethod.Dijkstra ? '#60a5fa' : '#34d399',
          width: 5
        }
      ];
    }

    if (this.comparisonResult) {
      return [
        {
          id: 'dijkstra-route',
          label: 'Dijkstra route',
          path: this.comparisonResult.dijkstra.path,
          color: '#60a5fa',
          offset: -6,
          width: 4.5
        },
        {
          id: 'astar-route',
          label: 'A* route',
          path: this.comparisonResult.aStar.path,
          color: '#34d399',
          offset: 0,
          width: 4.5
        },
        {
          id: 'astar-tgnn-route',
          label: 'A* TGNN route',
          path: this.comparisonResult.aStarTgnn.path,
          color: '#c084fc',
          offset: 6,
          width: 4.5
        }
      ];
    }

    return [];
  }

  get exploredNodeIds(): number[] {
    if (this.routeResult) {
      return this.routeResult.exploredNodeIds;
    }

    if (this.comparisonResult) {
        return [...new Set([
          ...this.comparisonResult.dijkstra.exploredNodeIds,
          ...this.comparisonResult.aStar.exploredNodeIds,
          ...this.comparisonResult.aStarTgnn.exploredNodeIds
        ])];
    }

    return [];
  }

  get availableNodes(): GraphNode[] {
    return this.graph?.nodes ?? [];
  }

  get selectedEdgeDetails(): SelectedEdgeDetails | null {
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

    return {
      edge,
      source,
      target,
      roadClassLabel: this.formatRoadClass(edge.roadClass),
      isOnHighlightedRoute: this.getRouteEdgeIds().has(edge.id)
    };
  }

  get selectedEdgeHeading(): string {
    const details = this.selectedEdgeDetails;
    return details ? `${details.source.name} → ${details.target.name}` : 'Select an edge';
  }

  onGraphChanged(): void {
    if (!this.selectedGraphName) {
      return;
    }

    this.isLoading = true;
    this.errorMessage = '';
    this.routeResult = null;
    this.comparisonResult = null;
    this.selectedEdgeId = null;

    this.graphApi.loadGraph(this.selectedGraphName).subscribe({
      next: () => this.reloadGraphContext(),
      error: () => {
        this.errorMessage = 'Failed to load the selected graph.';
        this.isLoading = false;
      }
    });
  }

  onImportFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const file = input?.files?.item(0) ?? null;
    this.importFile = file;
    this.importFileName = file?.name ?? '';
    this.importSuccessMessage = '';
  }

  importGraph(): void {
    if (!this.importFile || this.isImportingGraph) {
      return;
    }

    this.isImportingGraph = true;
    this.errorMessage = '';
    this.importSuccessMessage = '';

    this.graphApi.importGraph({
      file: this.importFile,
      graphName: this.importGraphName,
      displayName: this.importDisplayName,
      description: this.importDescription,
      activateAfterImport: this.activateImportedGraph
    }).subscribe({
      next: (importedGraph) => {
        this.importSuccessMessage = this.buildImportSuccessMessage(importedGraph);
        this.resetRouteAndSelectionState();
        this.resetImportForm();
        this.reloadGraphContext();
        this.isImportingGraph = false;
      },
      error: (error) => {
        this.errorMessage = error?.error?.detail ?? 'Graph import failed. Upload a valid .osm, .xml, or .graphml file.';
        this.isImportingGraph = false;
      }
    });
  }

  onEdgeSelected(edgeId: number | null): void {
    this.selectedEdgeId = edgeId;
  }

  clearSelectedEdge(): void {
    this.selectedEdgeId = null;
  }

  findRoute(): void {
    if (!this.canSubmitRoute()) {
      return;
    }

    this.isSubmittingRoute = true;
    this.errorMessage = '';
    this.comparisonResult = null;

    this.routingApi
      .findRoute({
        source: this.sourceNodeId,
        target: this.targetNodeId,
        algorithm: this.selectedAlgorithm,
        heuristic: this.getEffectiveHeuristic(this.selectedAlgorithm)
      })
      .subscribe({
        next: (result) => {
          this.routeResult = result;
          this.isSubmittingRoute = false;
        },
        error: () => {
          this.errorMessage = 'Route lookup failed for the selected nodes.';
          this.isSubmittingRoute = false;
        }
      });
  }

  compareRoutes(): void {
    if (!this.canSubmitRoute()) {
      return;
    }

    this.isSubmittingRoute = true;
    this.errorMessage = '';
    this.routeResult = null;

    this.routingApi
        .compareRoutes({
          source: this.sourceNodeId,
          target: this.targetNodeId,
          algorithm: this.getComparisonAlgorithm(),
          heuristic: this.selectedHeuristic
        })
      .subscribe({
        next: (result) => {
          this.comparisonResult = result;
          this.isSubmittingRoute = false;
        },
        error: () => {
          this.errorMessage = 'Route comparison failed for the selected nodes.';
          this.isSubmittingRoute = false;
        }
      });
  }

  formatSeconds(value: number): string {
    return `${value.toFixed(1)} s`;
  }

  formatMeters(value: number): string {
    return `${Math.round(value)} m`;
  }

  formatCoordinate(latitude: number, longitude: number): string {
    return `${latitude.toFixed(5)}, ${longitude.toFixed(5)}`;
  }

  get heuristicSelectDisabled(): boolean {
    return this.selectedAlgorithm !== RoutingMethod.AStar;
  }

  get compareButtonLabel(): string {
    return 'Compare Dijkstra vs A* vs A* TGNN';
  }

  get comparisonTitle(): string {
    return 'Dijkstra vs A* vs A* TGNN';
  }

  get routeResultTitle(): string {
    return this.routeResult ? this.getAlgorithmLabel(this.routeResult.algorithm) : '';
  }

  get comparisonEtaSpreadSeconds(): number {
    if (!this.comparisonResult) {
      return 0;
    }

    const etas = [
      this.comparisonResult.dijkstra.totalEtaSeconds,
      this.comparisonResult.aStar.totalEtaSeconds,
      this.comparisonResult.aStarTgnn.totalEtaSeconds
    ];

    return Math.max(...etas) - Math.min(...etas);
  }

  get comparisonPathStory(): string {
    if (!this.comparisonResult) {
      return '';
    }

    const dijkstraVsAStar = this.pathsEqual(this.comparisonResult.dijkstra.path, this.comparisonResult.aStar.path);
    const aStarVsTgnn = this.pathsEqual(this.comparisonResult.aStar.path, this.comparisonResult.aStarTgnn.path);

    if (!aStarVsTgnn) {
      return 'A* TGNN chooses a distinct route under the current adaptive traffic snapshot.';
    }

    if (!dijkstraVsAStar) {
      return 'Classical A* and Dijkstra already diverge here, but TGNN keeps the same corridor while exploring fewer nodes.';
    }

    return 'All three methods agree on the corridor here, so the demo should focus on explored-node reduction rather than path divergence.';
  }

  private reloadGraphContext(): void {
    forkJoin({
      graphs: this.graphApi.getAvailableGraphs(),
      graph: this.graphApi.getGraph(),
      stats: this.graphApi.getGraphStats()
    }).subscribe({
      next: ({ graphs, graph, stats }) => {
        this.availableGraphs = graphs;
        this.graph = graph;
        this.stats = stats;
        this.selectedGraphName = stats.graphName;
        this.ensureNodeSelection();
        this.ensureSelectedEdge();
        this.isLoading = false;
      },
      error: () => {
        this.errorMessage = 'PathMind API is not running. Start the backend to load map data.';
        this.isLoading = false;
      }
    });
  }

  private ensureNodeSelection(): void {
    const nodes = this.graph?.nodes ?? [];
    if (nodes.length < 2) {
      this.sourceNodeId = 0;
      this.targetNodeId = 0;
      return;
    }

    if (!nodes.some((node) => node.id === this.sourceNodeId)) {
      this.sourceNodeId = nodes[0].id;
    }

    if (!nodes.some((node) => node.id === this.targetNodeId) || this.targetNodeId === this.sourceNodeId) {
      this.targetNodeId = nodes[nodes.length - 1].id;
    }

    if (this.targetNodeId === this.sourceNodeId && nodes.length > 1) {
      this.targetNodeId = nodes[1].id;
    }
  }

  private ensureSelectedEdge(): void {
    if (!this.graph || this.selectedEdgeId === null) {
      return;
    }

    if (!this.graph.edges.some((edge) => edge.id === this.selectedEdgeId)) {
      this.selectedEdgeId = null;
    }
  }

  private getRouteEdgeIds(): Set<number> {
    if (!this.graph || this.routeOverlays.length === 0) {
      return new Set<number>();
    }

    const edgeIdByConnection = new Map<string, number>();
    for (const edge of this.graph.edges) {
      edgeIdByConnection.set(`${edge.sourceId}:${edge.targetId}`, edge.id);
    }

    const highlightedEdgeIds = new Set<number>();
    for (const overlay of this.routeOverlays) {
      for (let index = 0; index < overlay.path.length - 1; index++) {
        const edgeId = edgeIdByConnection.get(`${overlay.path[index]}:${overlay.path[index + 1]}`);
        if (edgeId !== undefined) {
          highlightedEdgeIds.add(edgeId);
        }
      }
    }

    return highlightedEdgeIds;
  }

  private canSubmitRoute(): boolean {
    return this.sourceNodeId > 0 && this.targetNodeId > 0 && this.sourceNodeId !== this.targetNodeId;
  }

  private getEffectiveHeuristic(algorithm: RoutingMethod): HeuristicType {
    if (algorithm === RoutingMethod.Dijkstra) {
      return HeuristicType.None;
    }

    if (algorithm === RoutingMethod.AStarTgnn) {
      return HeuristicType.Tgnn;
    }

    return this.selectedHeuristic;
  }

  private getComparisonAlgorithm(): RoutingMethod {
    return RoutingMethod.AStarTgnn;
  }

  private pathsEqual(left: number[], right: number[]): boolean {
    return left.length === right.length && left.every((nodeId, index) => nodeId === right[index]);
  }

  private getAlgorithmLabel(algorithm: RoutingMethod): string {
    return this.algorithms.find((option) => option.value === algorithm)?.label ?? 'A*';
  }

  private resetRouteAndSelectionState(): void {
    this.routeResult = null;
    this.comparisonResult = null;
    this.selectedEdgeId = null;
  }

  private resetImportForm(): void {
    this.importFile = null;
    this.importFileName = '';
    this.importGraphName = '';
    this.importDisplayName = '';
    this.importDescription = '';
    this.activateImportedGraph = true;
  }

  private buildImportSuccessMessage(importedGraph: ImportedGraph): string {
    const activationMessage = importedGraph.isActive ? ' and activated' : '';
    return `Imported ${importedGraph.displayName} (${importedGraph.nodeCount} nodes, ${importedGraph.edgeCount} edges)${activationMessage}.`;
  }

  private formatRoadClass(roadClass: string): string {
    return roadClass
      .split(/[-_\s]+/)
      .filter(Boolean)
      .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
      .join(' ');
  }
}
