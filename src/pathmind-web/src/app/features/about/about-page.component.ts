import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';

@Component({
  selector: 'app-about-page',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './about-page.component.html',
  styleUrl: './about-page.component.scss'
})
export class AboutPageComponent {
  readonly pillars = [
    'CSR graph representation for fast road-network traversal.',
    'Adaptive routing roadmap that evolves from Dijkstra to A* + TGNN.',
    'Event-driven architecture with Kafka, SignalR, and experiment telemetry.',
    'Research-oriented comparison of routing and edge-weight update methods.'
  ];
}
