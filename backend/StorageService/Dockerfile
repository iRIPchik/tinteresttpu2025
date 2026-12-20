FROM mcr.microsoft.com/dotnet/sdk:9.0 AS base
WORKDIR /src
COPY *.csproj ./
RUN dotnet restore StorageService.csproj
COPY . .

FROM base AS dev
EXPOSE 7034
CMD ["dotnet", "watch", "--project", "StorageService.csproj", "run", "--urls", "http://0.0.0.0:7034"]

FROM base AS build
RUN dotnet publish StorageService.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 7034
ENTRYPOINT ["dotnet", "StorageService.dll"]
