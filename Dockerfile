FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish HistoryService -c Release -o /out/history -p:UseAppHost=false
RUN dotnet publish TeacherService -c Release -o /out/teacher -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /out .
USER $APP_UID
HEALTHCHECK --interval=3s --timeout=2s --retries=20 CMD curl -fsS http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["dotnet"]
