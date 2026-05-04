import { CommonModule } from '@angular/common';
import {
  AfterViewInit,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  OnChanges,
  OnDestroy,
  Output,
  SimpleChanges,
  ViewChild
} from '@angular/core';
import maplibregl, { GeoJSONSource, LngLatBounds } from 'maplibre-gl';
import { GraphData } from '../../core/services/graph-api.service';

type FeatureCollection = GeoJSON.FeatureCollection;
type MapLayer = Parameters<maplibregl.Map['addLayer']>[0];

export interface MapRouteOverlay {
  id: string;
  label: string;
  path: number[];
  color: string;
  offset?: number;
  width?: number;
}

export interface MapVehicleMarker {
  id: number;
  latitude: number;
  longitude: number;
  isCompleted: boolean;
  label?: string;
}

export interface MapLegendItem {
  label: string;
  color: string;
}

export interface MapEdgeStatus {
  edgeId: number;
  color: string;
  opacity?: number;
  width?: number;
}

@Component({
  selector: 'app-traffic-map',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="map-frame">
      <div #container class="map-shell"></div>

      @if (hasLegend) {
        <div class="map-legend">
          @if (routeOverlays.length) {
            <div class="legend-group">
              <p>Routes</p>
              @for (overlay of routeOverlays; track overlay.id) {
                <div class="legend-item">
                  <span class="legend-swatch" [style.background]="overlay.color"></span>
                  <span>{{ overlay.label }}</span>
                </div>
              }
            </div>
          }

          @if (exploredNodeIds.length) {
            <div class="legend-group">
              <p>Search</p>
              <div class="legend-item">
                <span class="legend-swatch legend-swatch-node"></span>
                <span>Explored nodes</span>
              </div>
            </div>
          }

          @if (vehicleMarkers.length) {
            <div class="legend-group">
              <p>Simulation</p>
              <div class="legend-item">
                <span class="legend-swatch legend-swatch-vehicle"></span>
                <span>Moving vehicles</span>
              </div>
            </div>
          }

          @if (edgeLegendItems.length) {
            <div class="legend-group">
              <p>Traffic</p>
              @for (item of edgeLegendItems; track item.label) {
                <div class="legend-item">
                  <span class="legend-swatch" [style.background]="item.color"></span>
                  <span>{{ item.label }}</span>
                </div>
              }
            </div>
          }
        </div>
      }
    </div>
  `,
  styleUrl: './traffic-map.component.scss'
})
export class TrafficMapComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input() graph: GraphData | null = null;
  @Input() routeOverlays: MapRouteOverlay[] = [];
  @Input() exploredNodeIds: number[] = [];
  @Input() vehicleMarkers: MapVehicleMarker[] = [];
  @Input() edgeStatuses: MapEdgeStatus[] = [];
  @Input() edgeLegendItems: MapLegendItem[] = [];
  @Input() selectedEdgeId: number | null = null;
  @Output() readonly edgeSelected = new EventEmitter<number | null>();

  @ViewChild('container', { static: true }) private readonly container?: ElementRef<HTMLDivElement>;

  private map?: maplibregl.Map;

  get hasLegend(): boolean {
    return (
      this.routeOverlays.length > 0 ||
      this.exploredNodeIds.length > 0 ||
      this.vehicleMarkers.length > 0 ||
      this.edgeLegendItems.length > 0
    );
  }

  ngAfterViewInit(): void {
    if (!this.container) {
      return;
    }

    this.map = new maplibregl.Map({
      container: this.container.nativeElement,
      style: {
        version: 8,
        sources: {},
        layers: [
          {
            id: 'background',
            type: 'background',
            paint: {
              'background-color': '#0f172a'
            }
          }
        ]
      },
      center: [30.252, 50.519],
      zoom: 13,
      attributionControl: false
    });

    this.map.addControl(new maplibregl.NavigationControl({ visualizePitch: true }), 'top-right');
    this.map.on('load', () => {
      this.registerInteractionHandlers();
      this.renderGraph(true);
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (
      (
        changes['graph'] ||
        changes['routeOverlays'] ||
        changes['exploredNodeIds'] ||
        changes['vehicleMarkers'] ||
        changes['edgeStatuses'] ||
        changes['edgeLegendItems'] ||
        changes['selectedEdgeId']
      ) &&
      this.map?.isStyleLoaded()
    ) {
      this.renderGraph(Boolean(changes['graph']));
    }
  }

  ngOnDestroy(): void {
    this.map?.remove();
  }

  private renderGraph(shouldFitToGraph = false): void {
    if (!this.map || !this.graph) {
      return;
    }

    this.upsertSource('graph-edges', this.buildEdgesGeoJson());
    this.upsertSource('graph-nodes', this.buildNodesGeoJson());
    this.upsertSource('route-overlays', this.buildRouteOverlaysGeoJson());
    this.upsertSource('explored-nodes', this.buildExploredNodesGeoJson());
    this.upsertSource('vehicle-markers', this.buildVehicleMarkersGeoJson());
    this.upsertSource('selected-edge', this.buildSelectedEdgeGeoJson());

    this.ensureLayer({
      id: 'graph-edge-hitbox',
      type: 'line',
      source: 'graph-edges',
      paint: {
        'line-color': '#ffffff',
        'line-width': 16,
        'line-opacity': 0
      }
    });

    this.ensureLayer({
      id: 'graph-edges-line',
      type: 'line',
      source: 'graph-edges',
      paint: {
        'line-color': ['coalesce', ['get', 'statusColor'], '#38bdf8'],
        'line-width': ['coalesce', ['get', 'statusWidth'], 2.5],
        'line-opacity': ['coalesce', ['get', 'statusOpacity'], 0.34]
      }
    });

    this.ensureLayer({
      id: 'route-overlays-line',
      type: 'line',
      source: 'route-overlays',
      paint: {
        'line-color': ['coalesce', ['get', 'color'], '#f97316'],
        'line-width': ['coalesce', ['get', 'width'], 5],
        'line-offset': ['coalesce', ['get', 'offset'], 0],
        'line-opacity': 0.96
      }
    });

    this.ensureLayer({
      id: 'explored-nodes-circle',
      type: 'circle',
      source: 'explored-nodes',
      paint: {
        'circle-radius': 4.5,
        'circle-color': '#fde68a',
        'circle-opacity': 0.9,
        'circle-stroke-color': '#713f12',
        'circle-stroke-width': 1
      }
    });

    this.ensureLayer({
      id: 'graph-nodes-circle',
      type: 'circle',
      source: 'graph-nodes',
      paint: {
        'circle-radius': 3,
        'circle-color': '#f8fafc',
        'circle-opacity': 0.72,
        'circle-stroke-color': '#0f172a',
        'circle-stroke-width': 1
      }
    });

    this.ensureLayer({
      id: 'vehicle-markers-circle',
      type: 'circle',
      source: 'vehicle-markers',
      paint: {
        'circle-radius': [
          'case',
          ['boolean', ['get', 'isCompleted'], false],
          4,
          6
        ],
        'circle-color': [
          'case',
          ['boolean', ['get', 'isCompleted'], false],
          '#22c55e',
          '#f97316'
        ],
        'circle-stroke-color': '#f8fafc',
        'circle-stroke-width': 1.25
      }
    });

    this.ensureLayer({
      id: 'selected-edge-line',
      type: 'line',
      source: 'selected-edge',
      paint: {
        'line-color': '#f8fafc',
        'line-width': 7,
        'line-opacity': 1
      }
    });

    if (shouldFitToGraph) {
      this.fitToGraph();
    }
  }

  private buildEdgesGeoJson(): FeatureCollection {
    if (!this.graph) {
      return { type: 'FeatureCollection', features: [] };
    }

    const nodeById = new Map(this.graph.nodes.map((node) => [node.id, node]));
    const edgeStatusById = new Map(this.edgeStatuses.map((status) => [status.edgeId, status]));
    const features: GeoJSON.Feature<GeoJSON.LineString>[] = [];

    for (const edge of this.graph.edges) {
      const source = nodeById.get(edge.sourceId);
      const target = nodeById.get(edge.targetId);
      if (!source || !target) {
        continue;
      }

      const edgeStatus = edgeStatusById.get(edge.id);
      features.push({
        type: 'Feature',
        geometry: {
          type: 'LineString',
          coordinates: [
            [source.longitude, source.latitude],
            [target.longitude, target.latitude]
          ]
        },
        properties: {
          edgeId: edge.id,
          roadClass: edge.roadClass,
          statusColor: edgeStatus?.color ?? null,
          statusWidth: edgeStatus?.width ?? null,
          statusOpacity: edgeStatus?.opacity ?? null
        }
      });
    }

    return {
      type: 'FeatureCollection',
      features
    };
  }

  private buildRouteOverlaysGeoJson(): FeatureCollection {
    if (!this.graph || this.routeOverlays.length === 0) {
      return { type: 'FeatureCollection', features: [] };
    }

    const nodeById = new Map(this.graph.nodes.map((node) => [node.id, node]));
    const features: GeoJSON.Feature<GeoJSON.LineString>[] = [];

    for (const overlay of this.routeOverlays) {
      if (overlay.path.length < 2) {
        continue;
      }

      const coordinates: [number, number][] = [];
      for (const nodeId of overlay.path) {
        const node = nodeById.get(nodeId);
        if (!node) {
          continue;
        }

        coordinates.push([node.longitude, node.latitude]);
      }

      if (coordinates.length < 2) {
        continue;
      }

      features.push({
        type: 'Feature',
        geometry: {
          type: 'LineString',
          coordinates
        },
        properties: {
          overlayId: overlay.id,
          label: overlay.label,
          color: overlay.color,
          width: overlay.width ?? 5,
          offset: overlay.offset ?? 0
        }
      });
    }

    return {
      type: 'FeatureCollection',
      features
    };
  }

  private buildExploredNodesGeoJson(): FeatureCollection {
    if (!this.graph || this.exploredNodeIds.length === 0) {
      return { type: 'FeatureCollection', features: [] };
    }

    const exploredNodeIdSet = new Set(this.exploredNodeIds);

    return {
      type: 'FeatureCollection',
      features: this.graph.nodes
        .filter((node) => exploredNodeIdSet.has(node.id))
        .map((node) => ({
          type: 'Feature',
          geometry: {
            type: 'Point',
            coordinates: [node.longitude, node.latitude]
          },
          properties: {
            nodeId: node.id
          }
        }))
    };
  }

  private buildNodesGeoJson(): FeatureCollection {
    if (!this.graph) {
      return { type: 'FeatureCollection', features: [] };
    }

    return {
      type: 'FeatureCollection',
      features: this.graph.nodes.map((node) => ({
        type: 'Feature',
        geometry: {
          type: 'Point',
          coordinates: [node.longitude, node.latitude]
        },
        properties: {
          nodeId: node.id,
          name: node.name
        }
      }))
    };
  }

  private buildVehicleMarkersGeoJson(): FeatureCollection {
    return {
      type: 'FeatureCollection',
      features: this.vehicleMarkers.map((vehicle) => ({
        type: 'Feature',
        geometry: {
          type: 'Point',
          coordinates: [vehicle.longitude, vehicle.latitude]
        },
        properties: {
          vehicleId: vehicle.id,
          isCompleted: vehicle.isCompleted,
          label: vehicle.label ?? `Vehicle ${vehicle.id}`
        }
      }))
    };
  }

  private buildSelectedEdgeGeoJson(): FeatureCollection {
    if (!this.graph || this.selectedEdgeId === null) {
      return { type: 'FeatureCollection', features: [] };
    }

    const edge = this.graph.edges.find((candidate) => candidate.id === this.selectedEdgeId);
    if (!edge) {
      return { type: 'FeatureCollection', features: [] };
    }

    const source = this.graph.nodes.find((node) => node.id === edge.sourceId);
    const target = this.graph.nodes.find((node) => node.id === edge.targetId);
    if (!source || !target) {
      return { type: 'FeatureCollection', features: [] };
    }

    return {
      type: 'FeatureCollection',
      features: [
        {
          type: 'Feature',
          geometry: {
            type: 'LineString',
            coordinates: [
              [source.longitude, source.latitude],
              [target.longitude, target.latitude]
            ]
          },
          properties: {
            edgeId: edge.id
          }
        }
      ]
    };
  }

  private fitToGraph(): void {
    if (!this.map || !this.graph || this.graph.nodes.length === 0) {
      return;
    }

    const bounds = new LngLatBounds();
    for (const node of this.graph.nodes) {
      bounds.extend([node.longitude, node.latitude]);
    }

    this.map.fitBounds(bounds, {
      padding: 24,
      duration: 0
    });
  }

  private upsertSource(name: string, data: FeatureCollection): void {
    const source = this.map?.getSource(name) as GeoJSONSource | undefined;
    if (source) {
      source.setData(data);
      return;
    }

    this.map?.addSource(name, {
      type: 'geojson',
      data
    });
  }

  private registerInteractionHandlers(): void {
    if (!this.map) {
      return;
    }

    this.map.on('click', (event) => {
      const feature = this.getEdgeFeatureAtPoint(event.point);
      const edgeId = Number(feature?.properties?.['edgeId']);
      this.edgeSelected.emit(Number.isFinite(edgeId) ? edgeId : null);
    });

    this.map.on('mousemove', (event) => {
      const canvas = this.map?.getCanvas();
      if (!canvas) {
        return;
      }

      canvas.style.cursor = this.getEdgeFeatureAtPoint(event.point) ? 'pointer' : '';
    });
  }

  private getEdgeFeatureAtPoint(point: maplibregl.Point): maplibregl.MapGeoJSONFeature | undefined {
    if (!this.map?.getLayer('graph-edge-hitbox')) {
      return undefined;
    }

    const hitPadding = 6;
    const features = this.map.queryRenderedFeatures(
      [
        [point.x - hitPadding, point.y - hitPadding],
        [point.x + hitPadding, point.y + hitPadding]
      ],
      { layers: ['graph-edge-hitbox'] }
    );

    return features[0];
  }

  private ensureLayer(layer: MapLayer): void {
    if (this.map?.getLayer(layer.id)) {
      return;
    }

    this.map?.addLayer(layer);
  }
}
