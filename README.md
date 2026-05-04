# PathMind

PathMind is a transport IoT / IoV demo and research platform for **adaptive routing in time-dependent road graphs**. It combines:

- a live traffic simulation over an imported city road graph;
- adaptive edge-weight updates based on fuzzy clustering of traffic states;
- route comparison tooling for Dijkstra, A*, and the adaptive routing stack;
- ONNX-backed ML components, including the Irpin node-TGNN artifact used in the dissertation workflow.

The repository is set up so a fresh fork can start immediately with the **Irpin graph** and included **model artifacts**. No extra graph download or model export is required to run the demo.

## What problem this project studies

The core research problem is: **how to route well when road conditions change continuously and telemetry arrives as a stream**.

Classical shortest-path methods assume edge weights are stable enough to search once and trust the graph. In a real transport IoT setting that breaks down because:

- traffic changes while routing is happening;
- naive smoothing can be too slow to react to incidents;
- purely static heuristics ignore current traffic state;
- route quality depends not only on speed prediction error, but on how fast the graph state is updated and how well the search focuses on promising corridors.

The dissertation work behind this repository studies a combined approach:

1. **Adaptive fuzzy edge weighting**  
   Traffic state is represented by:
   - efficiency `η`
   - load `L`
   - speed trend `τ`

   These states are clustered into traffic regimes, converted into fuzzy rules, and used to infer `alpha(x)` automatically. Low `alpha` filters noise in stable flow; high `alpha` reacts quickly to incidents.

2. **Time-dependent routing support**  
   The routing stack uses the continuously updated graph state, and the repository also includes the **Irpin TGNN ONNX artifact** for node-speed prediction experiments and runtime integration.

In practical terms, the project is about building a routing system that:

- reacts faster to incidents;
- keeps route decisions explainable;
- stays runnable as a real software system, not only as offline notebooks.

## What is included in this fork-ready repository

The repo already contains the assets needed for a first run:

- **Irpin graph**: `data\\graphs\\irpin.json`
- **Active graph marker**: `data\\graphs\\.active-graph` -> `irpin`
- **Irpin node TGNN model**: `models\\irpin_tgnn_best.onnx`
- **Irpin TGNN metadata**: `models\\irpin_tgnn_metadata.json`
- **Edge-prediction ONNX artifacts**:
  - `models\\tgnn-edge-speed.onnx`
  - `models\\tgnn-edge-speed.metadata.json`

To make startup deterministic for forks and clean machines, the repository now also sets:

- `Graphs:DefaultGraph = irpin` in API config;
- `Graphs__DefaultGraph = irpin` in Docker Compose for both APIs.

So if someone clones the repo and runs Docker, the app starts on **Irpin by default**.

## Project structure

| Path | Purpose |
| --- | --- |
| `src\\PathMind.Api` | Main backend API: graph catalog, routing, fuzzy state, ML status, auth, persistence |
| `src\\PathMind.Simulation.Api` | Dedicated simulation API |
| `src\\PathMind.Simulation` | In-process traffic simulation engine |
| `src\\PathMind.Routing` | Routing engine and route comparison logic |
| `src\\PathMind.Graph` | Graph loading, storage, and active graph catalog |
| `src\\PathMind.FuzzyAdaptive` | Adaptive fuzzy inference for graph weight updates |
| `src\\PathMind.ML` | ONNX-backed ML services, including node TGNN runtime |
| `src\\PathMind.Messaging` | In-memory + Kafka messaging layer |
| `src\\PathMind.Persistence` | PostgreSQL / EF Core persistence |
| `src\\PathMind.DatasetGenerator` | Utility for generating offline training datasets |
| `src\\pathmind-web` | Angular frontend |
| `tests\\*` | Unit / integration test projects |
| `training\\` | Python training scripts and the Colab notebook for Irpin TGNN work |
| `data\\graphs` | Checked-in graph assets |
| `models\\` | Checked-in ONNX / metadata artifacts |

## Runtime architecture

For the full demo stack, Docker Compose starts:

- **Postgres** - application persistence
- **Kafka** - event bus for graph / simulation / adaptive updates
- **Kafka UI** - topic inspection
- **PathMind.Api** - main API on `localhost:5000`
- **PathMind.Simulation.Api** - simulation API on `localhost:5001`
- **Fuzzy trainer worker** - consumes traffic updates and emits adaptive rule updates
- **Angular web app** - UI on `localhost:4200`

## Quick start with Docker

### Prerequisites

- Docker Desktop

### Start everything

From the repository root:

```powershell
docker compose up -d --build
```

### Open the app

- UI: `http://localhost:4200`
- Main API Swagger: `http://localhost:5000/swagger`
- Simulation API Swagger: `http://localhost:5001/swagger`
- Kafka UI: `http://localhost:8081`

### Expected default state

After startup:

- the active graph is **Irpin**;
- the frontend opens against the Docker-backed APIs;
- the checked-in graph and model artifacts are already available;
- you can go straight to the simulation workspace without downloading anything else.

## Local development

### Backend

Requirements:

- .NET SDK 10
- PostgreSQL
- Kafka (or run the infra with Docker and the apps locally)

Main API:

```powershell
Set-Location .\src\PathMind.Api
dotnet run
```

Simulation API:

```powershell
Set-Location .\src\PathMind.Simulation.Api
dotnet run
```

### Frontend

```powershell
Set-Location .\src\pathmind-web
npm install
npm start
```

Dev UI:

- Angular dev server: `http://localhost:4201`

The dev proxy is already configured so:

- `/api/*` goes to the main API;
- `/api/simulation/*` goes to the simulation API.

## How to use the demo

### 1. Simulation

Open **Simulation -> Monitor** and start the simulation on the default graph.

This gives you:

- live vehicles on the graph;
- simulation ticks;
- a traffic stream that drives adaptive edge updates.

### 2. Routes

Open **Simulation -> Routes** to:

- search a single route;
- compare Dijkstra vs A*;
- visualize route overlays and explored nodes.

### 3. Clusters

Open **Simulation -> Clusters** to inspect the adaptive layer:

- KPI summary for updated road segments;
- 3D feature space over `η`, `L`, and `τ`;
- generated fuzzy rules with `alpha`, `μ`, and `σ`;
- selected-road-segment details;
- a direct handoff into **Congestion** for the same edge.

### 4. Congestion

Open **Simulation -> Congestion** to inspect the selected edge on the live map:

- edge coloring by current traffic pressure;
- selected-edge highlighting;
- relative load and vehicle count on the segment.

## Testing

Run all .NET tests from the repo root:

```powershell
dotnet test .\PathMind.slnx
```

Build the frontend:

```powershell
Set-Location .\src\pathmind-web
npm run build
```

## Training and research artifacts

The repository also contains the training-side work:

- `training\\train_irpin_tgnn_colab.ipynb` - Colab notebook used for Irpin TGNN experiments
- `training\\train_tgnn.py` - local training script
- `training\\generate_training_data.py` - dataset generation helper
- `src\\PathMind.DatasetGenerator` - .NET-side dataset generator

These are useful if you want to reproduce or extend the research pipeline, but **they are not required to run the demo**.

## Notes for forks

If you fork this repository, the easiest first run is still:

```powershell
docker compose up -d --build
```

Because the fork already includes:

- graph files;
- active graph selection;
- model artifacts;
- default graph configuration;
- web, API, simulation, worker, Kafka, and Postgres wiring.

That means a fork should be runnable as a self-contained demo repository, not as a skeleton that still needs manual asset recovery.
