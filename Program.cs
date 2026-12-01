using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PCZoneMVC.Services;
using PCZoneMVC.Services.Patterns;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// 1. Singleton Pattern: Kho dữ liệu trung tâm duy nhất toàn hệ thống
builder.Services.AddSingleton<IDataStore>(_ => InMemoryDataStore.Instance);

// 2. Core Business Services (Chain of Responsibility & State Pattern)
builder.Services.AddScoped<ICompatibilityEngine, CompatibilityEngine>();
builder.Services.AddScoped<IOrderStateMachine, OrderStateMachine>();
builder.Services.AddScoped<IWarrantyService, WarrantyService>();

// 3. GoF Design Patterns Registration (Builder, Factory Method, Observer, Facade)
builder.Services.AddScoped<IPcOrderBuilder, CustomPcOrderBuilder>();
builder.Services.AddSingleton<ISerialGeneratorFactory, SerialGeneratorFactory>();

builder.Services.AddScoped<IOrderObserver, InventoryReservationObserver>();
builder.Services.AddScoped<IOrderObserver, WarrantyActivationObserver>();
builder.Services.AddScoped<IOrderObserver, AuditLogObserver>();
builder.Services.AddScoped<IOrderEventPublisher, OrderEventPublisher>();

builder.Services.AddScoped<IOrderFulfillmentFacade, OrderFulfillmentFacade>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Builder}/{action=Index}/{id?}");

app.Run();
