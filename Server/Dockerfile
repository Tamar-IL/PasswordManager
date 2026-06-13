# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# העתקת כל קבצי השרת (פרויקט ה-API מפנה לפרויקטים BL/DAL/DTO/Entities וכו')
COPY . .

RUN dotnet restore "API/API.csproj"
RUN dotnet publish "API/API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Railway/Render מזריקים PORT בזמן ריצה; Program.cs מאזין עליו אוטומטית.
# ערך ברירת מחדל למקרה שאין PORT.
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "API.dll"]
