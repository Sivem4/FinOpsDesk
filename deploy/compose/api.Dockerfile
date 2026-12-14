FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:90e7fd8e883c907d946b623372587fbca8c4f89e10823881f38409610c907fde AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/backend/FinOpsDesk.SharedKernel/FinOpsDesk.SharedKernel.csproj src/backend/FinOpsDesk.SharedKernel/
COPY src/backend/Modules/FinOpsDesk.Modules.Access/FinOpsDesk.Modules.Access.csproj src/backend/Modules/FinOpsDesk.Modules.Access/
COPY src/backend/Modules/FinOpsDesk.Modules.Reconciliation/FinOpsDesk.Modules.Reconciliation.csproj src/backend/Modules/FinOpsDesk.Modules.Reconciliation/
COPY src/backend/FinOpsDesk.Api/FinOpsDesk.Api.csproj src/backend/FinOpsDesk.Api/
RUN dotnet restore src/backend/FinOpsDesk.Api/FinOpsDesk.Api.csproj
COPY src/backend/FinOpsDesk.SharedKernel/ src/backend/FinOpsDesk.SharedKernel/
COPY src/backend/Modules/FinOpsDesk.Modules.Access/ src/backend/Modules/FinOpsDesk.Modules.Access/
COPY src/backend/Modules/FinOpsDesk.Modules.Reconciliation/ src/backend/Modules/FinOpsDesk.Modules.Reconciliation/
COPY src/backend/FinOpsDesk.Api/ src/backend/FinOpsDesk.Api/
RUN dotnet publish src/backend/FinOpsDesk.Api/FinOpsDesk.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:db6fcdd710c211641d62440426fc18c60a374901a3d50a9861efb033d09dfd5c
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
COPY deploy/compose/api-entrypoint.sh /opt/finopsdesk/api-entrypoint
RUN chmod 0755 /opt/finopsdesk/api-entrypoint
USER $APP_UID
EXPOSE 8443
ENTRYPOINT ["/opt/finopsdesk/api-entrypoint"]
