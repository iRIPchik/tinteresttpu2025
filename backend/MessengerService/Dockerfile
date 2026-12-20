FROM mcr.microsoft.com/dotnet/sdk:9.0 AS base
WORKDIR /src
COPY MessengerService/*.csproj MessengerService/
COPY StorageService/*.csproj StorageService/
RUN dotnet restore MessengerService/MessengerService.csproj
COPY MessengerService/ MessengerService/
COPY StorageService/ StorageService/
WORKDIR /src/MessengerService

FROM base AS dev
EXPOSE 7032
CMD ["dotnet", "watch", "--project", "MessengerService.csproj", "run", "--urls", "http://0.0.0.0:7032"]

FROM base AS build
RUN dotnet publish MessengerService.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 7032
ENTRYPOINT ["dotnet", "MessengerService.dll"]
