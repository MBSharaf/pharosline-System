# Runtime image only. Build the app first: deploy/deploy.sh does it and copies the result next to this file.
FROM mcr.microsoft.com/dotnet/aspnet:11.0
RUN apt-get update \
 && apt-get install -y --no-install-recommends fonts-noto-core fonts-noto-color-emoji python3 python3-venv curl ca-certificates \
 # Ubuntu's chromium package is only a snap stub, so use Google's own package for the PDF renderer
 && curl -fsSLo /tmp/chrome.deb https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb \
 && apt-get install -y --no-install-recommends /tmp/chrome.deb && rm /tmp/chrome.deb \
 && python3 -m venv /opt/tts && /opt/tts/bin/pip install --no-cache-dir edge-tts==7.4.2 \
 && rm -rf /var/lib/apt/lists/* \
 && groupadd -g 10500 pharos && useradd -u 10500 -g 10500 -m pharos
ENV PATH="/opt/tts/bin:${PATH}" ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://0.0.0.0:8080 \
    Security__KeyRingPath=/data/keys Content__AssetRoot=/data/content-assets Fawzy__KnowledgeRoot=/app/company
WORKDIR /app
COPY app/ ./
COPY company/ ./company/
USER pharos
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s CMD curl -fsS http://127.0.0.1:8080/api/health || exit 1
ENTRYPOINT ["dotnet", "Pharos.Api.dll"]
