# Zebda.Web — build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json nuget.config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Zebda.ApiClient/Zebda.ApiClient.csproj src/Zebda.ApiClient/
COPY src/Zebda.Ui/Zebda.Ui.csproj src/Zebda.Ui/
COPY src/Zebda.Web/Zebda.Web.csproj src/Zebda.Web/
RUN dotnet restore src/Zebda.Web/Zebda.Web.csproj

COPY src/Zebda.ApiClient/ src/Zebda.ApiClient/
COPY src/Zebda.Ui/ src/Zebda.Ui/
COPY src/Zebda.Web/ src/Zebda.Web/
# Compile the committed generated client as-is (CI checks that it is up to date).
RUN dotnet publish src/Zebda.Web/Zebda.Web.csproj -c Release -o /app/publish --no-restore -p:ZebdaGenerateClient=false

# Debian-based runtime (ICU available for the Arabic culture).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "Zebda.Web.dll"]
