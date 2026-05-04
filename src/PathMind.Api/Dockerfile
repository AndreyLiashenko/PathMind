FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/PathMind.Api/PathMind.Api.csproj src/PathMind.Api/
COPY src/PathMind.Core/PathMind.Core.csproj src/PathMind.Core/
COPY src/PathMind.FuzzyAdaptive/PathMind.FuzzyAdaptive.csproj src/PathMind.FuzzyAdaptive/
COPY src/PathMind.Graph/PathMind.Graph.csproj src/PathMind.Graph/
COPY src/PathMind.Messaging/PathMind.Messaging.csproj src/PathMind.Messaging/
COPY src/PathMind.ML/PathMind.ML.csproj src/PathMind.ML/
COPY src/PathMind.Persistence/PathMind.Persistence.csproj src/PathMind.Persistence/
COPY src/PathMind.Routing/PathMind.Routing.csproj src/PathMind.Routing/
COPY src/PathMind.Simulation/PathMind.Simulation.csproj src/PathMind.Simulation/

RUN dotnet restore src/PathMind.Api/PathMind.Api.csproj

COPY src ./src
COPY data ./data
COPY models ./models

RUN dotnet publish src/PathMind.Api/PathMind.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish ./
COPY --from=build /src/data ./data
COPY --from=build /src/models ./models

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "PathMind.Api.dll"]
