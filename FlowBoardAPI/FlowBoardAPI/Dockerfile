FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["FlowBoardAPI/FlowBoardAPI.csproj", "FlowBoardAPI/"]
RUN dotnet restore "FlowBoardAPI/FlowBoardAPI.csproj"
COPY . .
WORKDIR "/src/FlowBoardAPI"
RUN dotnet publish "FlowBoardAPI.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "FlowBoardAPI.dll"]
