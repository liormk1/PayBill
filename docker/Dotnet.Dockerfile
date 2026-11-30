FROM mcr.microsoft.com/dotnet/sdk:11.0.100 AS build
ARG PROJECT
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props NuGet.Config ./
COPY src/ ./src/
RUN dotnet publish "src/${PROJECT}/${PROJECT}.csproj" --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0.0
ARG PROJECT
ENV PAYBILL_ASSEMBLY="${PROJECT}.dll"
WORKDIR /app
COPY --from=build /app/ ./
USER app
CMD ["sh", "-c", "exec dotnet \"$PAYBILL_ASSEMBLY\""]
