# Stage 1: Build and publish ASP.NET Core (.NET 10) app
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Sih1465Portal.csproj", "./"]
RUN dotnet restore "Sih1465Portal.csproj"

COPY . .
RUN dotnet publish "Sih1465Portal.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .
COPY ["curriculum_portal.db", "./curriculum_portal.db"]

EXPOSE 80

ENTRYPOINT ["dotnet", "Sih1465Portal.dll"]
