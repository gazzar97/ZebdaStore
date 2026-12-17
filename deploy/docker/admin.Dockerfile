# Zebda.Admin — build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json nuget.config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Zebda.ApiClient/Zebda.ApiClient.csproj src/Zebda.ApiClient/
COPY src/Zebda.Ui/Zebda.Ui.csproj src/Zebda.Ui/
COPY src/Zebda.Admin/Zebda.Admin.csproj src/Zebda.Admin/
# RequiresAspNetWebAssets (restore + publish): the SDK only infers it from .razor files, which are not
# copied yet at restore time; without it the image has no _framework/blazor.web.js.
RUN dotnet restore src/Zebda.Admin/Zebda.Admin.csproj -p:RequiresAspNetWebAssets=true

COPY src/Zebda.ApiClient/ src/Zebda.ApiClient/
COPY src/Zebda.Ui/ src/Zebda.Ui/
COPY src/Zebda.Admin/ src/Zebda.Admin/
# Compile the committed generated client as-is (CI checks that it is up to date).
RUN dotnet publish src/Zebda.Admin/Zebda.Admin.csproj -c Release -o /app/publish --no-restore -p:ZebdaGenerateClient=false -p:RequiresAspNetWebAssets=true

# Debian-based runtime (ICU available for the Arabic culture).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "Zebda.Admin.dll"]
