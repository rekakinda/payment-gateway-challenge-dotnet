using System.Text.Json.Serialization;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<PaymentsRepository>();

BankOptions bankOptions = builder.Configuration.GetSection(BankOptions.SectionName).Get<BankOptions>()
    ?? throw new InvalidOperationException($"Missing '{BankOptions.SectionName}' configuration.");
builder.Services.AddHttpClient<IBankClient, BankClient>(client =>
{
    client.BaseAddress = bankOptions.BaseUrl;
    client.Timeout = bankOptions.Timeout;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
