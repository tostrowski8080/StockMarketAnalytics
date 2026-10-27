# Etap 1: Budowanie aplikacji (.NET 10 LTS SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY ["StockAnalytics.Api/StockAnalytics.Api.csproj", "StockAnalytics.Api/"]
RUN dotnet restore "StockAnalytics.Api/StockAnalytics.Api.csproj"

COPY . .
WORKDIR "/src/StockAnalytics.Api"
RUN dotnet publish "StockAnalytics.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etap 2: Obraz uruchomieniowy (.NET 10 LTS Runtime)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app

# Wsparcie dla stref czasowych i kultur (wymagane przy operacjach na godzinach sesji giełdowych)
RUN apk add --no-cache icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "StockAnalytics.Api.dll"]