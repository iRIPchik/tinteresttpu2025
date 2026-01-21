FROM mcr.microsoft.com/dotnet/sdk:9.0 AS base
WORKDIR /src
COPY *.csproj ./
RUN dotnet restore
COPY . .

FROM base AS dev
EXPOSE 7031
CMD ["dotnet", "watch", "--project", "TInterestAPI.csproj", "run", "--urls", "http://0.0.0.0:7031"]

FROM base AS build
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 7031
ENTRYPOINT ["dotnet", "TInterestAPI.dll"]
