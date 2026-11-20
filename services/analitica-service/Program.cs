using Microsoft.EntityFrameworkCore;


using System.ComponentModel.DataAnnotations;


using System.ComponentModel.DataAnnotations.Schema;


using System.Text.Json.Serialization;


using Microsoft.EntityFrameworkCore.Infrastructure;





using Microsoft.AspNetCore.Authentication.JwtBearer;


using Microsoft.IdentityModel.Tokens;


using Microsoft.AspNetCore.Authorization;


using System.Text;





using RabbitMQ.Client;


using RabbitMQ.Client.Events;


using System.Text.Json;


using System.Threading.Channels;





var builder = WebApplication.CreateBuilder(args);


builder.Services.AddCors();


builder.Services.AddDbContext<AnaliticaDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlOpts => sqlOpts.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)
));





builder.Services.AddHostedService<RabbitMqListener>();





builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)


    .AddJwtBearer(options => {


        options.TokenValidationParameters = new TokenValidationParameters {


            ValidateIssuerSigningKey = true,


            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"])),


            ValidateIssuer = false, ValidateAudience = false


        };


    });


builder.Services.AddAuthorization();





var app = builder.Build();


app.UseCors(b => b.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());


app.UseAuthentication();


app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/metricas", [Authorize(Roles = "admin,biomedico,auditor")] async (AnaliticaDb db) => Results.Ok(new { metricas = await db.Metricas.ToListAsync() }));





using (var scope = app.Services.CreateScope()) { 


    var dbContext = scope.ServiceProvider.GetRequiredService<AnaliticaDb>();


    try {


        var creator = (DatabaseFacade)dbContext.Database;


        var relationalCreator = creator.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();


        relationalCreator.EnsureCreated();


        relationalCreator.CreateTables();


    } catch {}


}


app.Run();





public class AnaliticaDb : DbContext {


    public AnaliticaDb(DbContextOptions<AnaliticaDb> options) : base(options) { }


    public DbSet<Metrica> Metricas => Set<Metrica>();


    protected override void OnModelCreating(ModelBuilder modelBuilder) { modelBuilder.HasDefaultSchema("analitica"); }


}





public class Metrica {


    [Key] public Guid Id { get; set; } = Guid.NewGuid();


    public string Nombre { get; set; } = "";


    public double Valor { get; set; }


}





public class RabbitMqListener : BackgroundService {
    private readonly IServiceProvider _sp;
    private IConnection? _connection;
    private IModel? _channel;
    public RabbitMqListener(IServiceProvider sp) { _sp = sp; }
    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        while (!stoppingToken.IsCancellationRequested) {
            try {
                var factory = new ConnectionFactory() { 
                    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq",
                    AutomaticRecoveryEnabled = true,
                    NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
                };
                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();
                
                var queues = new[] { "activos_q", "mantenimientos_q", "movimientos_q" };
                foreach(var q in queues) {
                    _channel.QueueDeclare(queue: q, durable: false, exclusive: false, autoDelete: false, arguments: null);
                    var consumer = new EventingBasicConsumer(_channel);
                    consumer.Received += (model, ea) => {
                        try {
                            var body = ea.Body.ToArray();
                            var message = Encoding.UTF8.GetString(body);
                            ProcessMessage(q, message);
                            _channel?.BasicAck(ea.DeliveryTag, multiple: false);
                        } catch (Exception ex) {
                            Console.WriteLine($"[RabbitMQ Analítica Process Error]: {ex.Message}");
                            try {
                                _channel?.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
                            } catch {}
                        }
                    };
                    _channel.BasicConsume(queue: q, autoAck: false, consumer: consumer);
                }
                Console.WriteLine("[RabbitMQ Analítica] Listener conectado y escuchando colas exitosamente.");
                break;
            } catch (Exception e) {
                Console.WriteLine($"[RabbitMQ Analítica Listener Init]: Reintentando conexión con RabbitMQ... ({e.Message})");
                try {
                    await Task.Delay(5000, stoppingToken);
                } catch (TaskCanceledException) {
                    break;
                }
            }
        }

        while (!stoppingToken.IsCancellationRequested) {
            try {
                await Task.Delay(10000, stoppingToken);
            } catch (TaskCanceledException) {
                break;
            }
        }
    }


    


    private void ProcessMessage(string queue, string message) {


        using var scope = _sp.CreateScope();


        var db = scope.ServiceProvider.GetRequiredService<AnaliticaDb>();


        try {


            var doc = JsonDocument.Parse(message);


            var action = doc.RootElement.GetProperty("Action").GetString();


            


            var metricName = queue == "activos_q" ? "Total_Activos_Nuevos" : 


                             queue == "mantenimientos_q" ? "Total_Mantenimientos" : 


                             "Total_Movimientos";





            if (action == "Created") {


                var metric = db.Metricas.FirstOrDefault(m => m.Nombre == metricName);


                if (metric == null) {


                    metric = new Metrica { Nombre = metricName, Valor = 1 };


                    db.Metricas.Add(metric);


                } else {


                    metric.Valor += 1;


                }


                db.SaveChanges();


            }


        } catch (Exception e) {


            Console.WriteLine($"Error processing message: {e.Message}");


        }


    }


}


