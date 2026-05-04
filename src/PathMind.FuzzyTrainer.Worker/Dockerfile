FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/PathMind.FuzzyTrainer.Worker/PathMind.FuzzyTrainer.Worker.csproj src/PathMind.FuzzyTrainer.Worker/
COPY src/PathMind.Core/PathMind.Core.csproj src/PathMind.Core/
COPY src/PathMind.FuzzyAdaptive/PathMind.FuzzyAdaptive.csproj src/PathMind.FuzzyAdaptive/
COPY src/PathMind.Messaging/PathMind.Messaging.csproj src/PathMind.Messaging/

RUN dotnet restore src/PathMind.FuzzyTrainer.Worker/PathMind.FuzzyTrainer.Worker.csproj

COPY src ./src

RUN dotnet publish src/PathMind.FuzzyTrainer.Worker/PathMind.FuzzyTrainer.Worker.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish ./

ENTRYPOINT ["dotnet", "PathMind.FuzzyTrainer.Worker.dll"]
