# פריסה מאוחדת: שרת .NET 8 שמגיש גם את לקוח ה-React - שירות אחד, כתובת אחת.

# ---- שלב 1: בניית הלקוח ----
FROM node:20-alpine AS client
WORKDIR /client
COPY Client/package.json Client/package-lock.json ./
RUN npm ci
COPY Client/ ./
# אותו דומיין -> כתובת API יחסית
ENV VITE_API_URL=/api/
RUN npx vite build

# ---- שלב 2: בניית השרת ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS server
WORKDIR /src
COPY Server/ ./
RUN dotnet restore "API/API.csproj"
RUN dotnet publish "API/API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# ---- שלב 3: הרצה ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=server /app/publish .
COPY --from=client /client/dist ./wwwroot

# הפלטפורמה מזריקה PORT בזמן ריצה; Program.cs מאזין עליו. ברירת מחדל: 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "API.dll"]
