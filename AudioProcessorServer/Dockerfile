FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["AudioProcessorServer.csproj", "./"]
RUN dotnet restore "AudioProcessorServer.csproj"

COPY . .
RUN dotnet build "AudioProcessorServer.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "AudioProcessorServer.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

RUN apt-get update && \
    apt-get install -y ffmpeg curl && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/*

RUN mkdir -p /app/FileStore
RUN mkdir -p /app/Models

COPY --from=publish /app/publish .

RUN if [ ! -f /app/Models/ggml-base.bin ]; then \
    curl -L https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin \
    -o /app/Models/ggml-base.bin; \
    fi

EXPOSE 80
EXPOSE 443

ENTRYPOINT ["dotnet", "AudioProcessorServer.dll"]
