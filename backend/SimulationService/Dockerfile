FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY SimulationService/SimulationService.csproj SimulationService/
RUN dotnet restore SimulationService/SimulationService.csproj

COPY SimulationService/ SimulationService/
WORKDIR /src/SimulationService
RUN dotnet publish SimulationService.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY --from=build /out .

ENTRYPOINT ["dotnet", "SimulationService.dll"]
