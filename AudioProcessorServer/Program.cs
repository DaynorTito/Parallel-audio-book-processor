using Microsoft.EntityFrameworkCore;
using AudioProcessorServer.Data;
using AudioProcessorServer.Services;
using AudioProcessorServer.Services.Sequential;
using Minio;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        builder =>
        {
            builder.AllowAnyOrigin()
                   .AllowAnyMethod()
                   .AllowAnyHeader();
        });
});

builder.Services.AddDbContext<AudioDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<IMinioClient>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var endpoint = config["MinIO:Endpoint"] ?? "localhost:9000";
    var accessKey = config["MinIO:AccessKey"] ?? "minioadmin";
    var secretKey = config["MinIO:SecretKey"] ?? "minioadmin123";
    var useSSL = config.GetValue<bool>("MinIO:UseSSL", false);

    return new MinioClient()
        .WithEndpoint(endpoint)
        .WithCredentials(accessKey, secretKey)
        .WithSSL(useSSL)
        .Build();
});
builder.Services.AddScoped<IAudioFilterService, AudioFilterService>();
builder.Services.AddScoped<IObjectStorageService, ObjectStorageService>();
builder.Services.AddScoped<IAudioCompressionService, AudioCompressionService>();
builder.Services.AddSingleton<ISpeechToTextService, SpeechToTextService>();

var processingMode = builder.Configuration.GetValue<string>("ProcessingMode:Mode", "Parallel");
var enableBackgroundProcessing = builder.Configuration.GetValue<bool>("ProcessingMode:EnableBackgroundProcessing", true);

Console.WriteLine($"==================================================");
Console.WriteLine($"Audio Processor - Processing Mode: {processingMode}");
Console.WriteLine($"Background Processing: {(enableBackgroundProcessing ? "Enabled" : "Disabled")}");
Console.WriteLine($"==================================================");

if (processingMode.Equals("Sequential", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddScoped<IAudioProcessingOrchestrator, SequentialAudioProcessingOrchestrator>();
    builder.Services.AddScoped<IParallelBatchProcessor, SequentialBatchProcessor>();
    Console.WriteLine("Using SEQUENTIAL implementation (no parallelism)");
}
else
{
    builder.Services.AddScoped<IAudioProcessingOrchestrator, AudioProcessingOrchestrator>();
    builder.Services.AddScoped<IParallelBatchProcessor, ParallelBatchProcessor>();
    Console.WriteLine("Using PARALLEL implementation (TPL, async/await)");
}

builder.Services.AddScoped<IAudioStorageService, AudioStorageService>();

if (enableBackgroundProcessing 
    //&& !processingMode.Equals("Sequential", StringComparison.OrdinalIgnoreCase)
    )
{
    builder.Services.AddSingleton<IBackgroundAudioProcessor, BackgroundAudioProcessor>();
    builder.Services.AddHostedService<BackgroundAudioProcessor>(provider =>
        provider.GetRequiredService<IBackgroundAudioProcessor>() as BackgroundAudioProcessor);
    Console.WriteLine("Background processing service registered");
}
else
{
    Console.WriteLine("Background processing disabled or not available in sequential mode");
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

var fileStorePath = Path.Combine(Directory.GetCurrentDirectory(), "FileStore");
if (!Directory.Exists(fileStorePath))
{
    Directory.CreateDirectory(fileStorePath);
}

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AudioDbContext>();
    dbContext.Database.EnsureCreated();

    var objectStorage = scope.ServiceProvider.GetRequiredService<IObjectStorageService>();
    await objectStorage.EnsureBucketExistsAsync();
}

app.Run();
