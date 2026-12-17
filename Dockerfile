# syntax=docker/dockerfile:1

# The images that run on a server and must be reproducible: the MOCK payment terminal and the
# platform-neutral tests. The WinForms application cannot run in a Linux container and stays out.
#
# Base images are pinned by version and digest. The SDK matches global.json; the runtime is the
# one that SDK ships. Dependabot proposes updates.
ARG SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:1c547a334138af68cb39bc40ac7cb312d805818994691ac7bd4548340947a0fa
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled@sha256:b0d2fb5222beaf8dd6501192a8cafbef42a04fcfcc72602ecd4c4e756aacc2fb

# Restore first, from the project files and lock files only, so that the layer is reused until a
# dependency changes. --locked-mode fails if a lock file does not match.
FROM ${SDK_IMAGE} AS restore
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/LightPOS.Core/LightPOS.Core.csproj src/LightPOS.Core/packages.lock.json src/LightPOS.Core/
COPY src/LightPOS.Data/LightPOS.Data.csproj src/LightPOS.Data/packages.lock.json src/LightPOS.Data/
COPY src/LightPOS.Infrastructure/LightPOS.Infrastructure.csproj src/LightPOS.Infrastructure/packages.lock.json src/LightPOS.Infrastructure/
COPY src/LightPOS.Presentation/LightPOS.Presentation.csproj src/LightPOS.Presentation/packages.lock.json src/LightPOS.Presentation/
COPY src/LightPOS.PaymentMock/LightPOS.PaymentMock.csproj src/LightPOS.PaymentMock/packages.lock.json src/LightPOS.PaymentMock/
COPY tests/LightPOS.UnitTests/LightPOS.UnitTests.csproj tests/LightPOS.UnitTests/packages.lock.json tests/LightPOS.UnitTests/
COPY tests/LightPOS.IntegrationTests/LightPOS.IntegrationTests.csproj tests/LightPOS.IntegrationTests/packages.lock.json tests/LightPOS.IntegrationTests/
RUN dotnet restore src/LightPOS.PaymentMock --locked-mode \
 && dotnet restore tests/LightPOS.UnitTests --locked-mode \
 && dotnet restore tests/LightPOS.IntegrationTests --locked-mode
COPY src/LightPOS.Core/ src/LightPOS.Core/
COPY src/LightPOS.Data/ src/LightPOS.Data/
COPY src/LightPOS.Infrastructure/ src/LightPOS.Infrastructure/
COPY src/LightPOS.Presentation/ src/LightPOS.Presentation/
COPY src/LightPOS.PaymentMock/ src/LightPOS.PaymentMock/

FROM restore AS publish
RUN dotnet publish src/LightPOS.PaymentMock -c Release --no-restore -o /app

# The unit and integration tests. Results go to /artifacts, which docker-compose.yml mounts from
# ./artifacts. With LIGHTPOS_PAYMENT_MOCK_URL set, the payment tests use that terminal instead of
# one in the test process.
FROM restore AS tests
COPY tests/LightPOS.UnitTests/ tests/LightPOS.UnitTests/
COPY tests/LightPOS.IntegrationTests/ tests/LightPOS.IntegrationTests/
COPY tests/fixtures/legacy/POS.db tests/fixtures/legacy/POS.db
RUN dotnet build tests/LightPOS.UnitTests -c Release --no-restore \
 && dotnet build tests/LightPOS.IntegrationTests -c Release --no-restore
COPY docker/run-tests.sh /usr/local/bin/run-tests
RUN chmod 755 /usr/local/bin/run-tests
ENTRYPOINT ["run-tests"]

# The MOCK payment terminal. The chiseled image has no shell and no package manager and runs as the
# non-root user "app".
FROM ${RUNTIME_IMAGE} AS payment-mock
WORKDIR /app
COPY --from=publish /app .
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
HEALTHCHECK --interval=5s --timeout=4s --start-period=10s --retries=6 \
    CMD ["dotnet", "LightPOS.PaymentMock.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "LightPOS.PaymentMock.dll"]
LABEL org.opencontainers.image.title="LightPOS payment terminal (MOCK)" \
      org.opencontainers.image.description="Simulated card terminal for LightPOS. No real payment ever happens." \
      org.opencontainers.image.licenses="MIT"
