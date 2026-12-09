FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/SupportAgent.Core/SupportAgent.Core.csproj src/SupportAgent.Core/
COPY src/SupportAgent.AspNetHost/SupportAgent.AspNetHost.csproj src/SupportAgent.AspNetHost/

RUN dotnet restore src/SupportAgent.AspNetHost/SupportAgent.AspNetHost.csproj

COPY src/SupportAgent.Core/ src/SupportAgent.Core/
COPY src/SupportAgent.AspNetHost/ src/SupportAgent.AspNetHost/

RUN dotnet publish src/SupportAgent.AspNetHost/SupportAgent.AspNetHost.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "SupportAgent.AspNetHost.dll"]