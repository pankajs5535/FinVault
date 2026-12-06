
using FinVault.API.Extensions;
using FinVault.API.Filters;

var builder = WebApplication.CreateBuilder(args);

// 1. CONFIGURE LOGGING

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// 2. REGISTER CONTROLLERS AND VALIDATION FILTER

builder.Services.AddControllers(options =>
{
    options.Filters.AddService<ValidationFilter>();
});

// 3. DEPENDENCY INJECTION

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();



if (app.Environment.IsDevelopment())
{
    await DatabaseSeeder.SeedAdministratorAsync(
        app.Services,
        app.Configuration);
}

// 4. GLOBAL EXCEPTION HANDLING

app.UseGlobalExceptionMiddleware();

// 5. SWAGGER

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 6. HTTP PIPELINE

app.UseHttpsRedirection();

// 7. CORS
app.UseCors("FinVaultCors");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
