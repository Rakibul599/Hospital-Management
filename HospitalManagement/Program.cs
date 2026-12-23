using HospitalManagement.Data;
using HospitalManagement.Middleware;
using HospitalManagement.Repositories;
using HospitalManagement.Services;
using NHibernate;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews()
    .ConfigureApiBehaviorOptions(options =>
    {
        // All validation is done in the service layer and returned via GlobalExceptionHandlerMiddleware
        options.SuppressModelStateInvalidFilter = true;
    });

// Database: NHibernate. One session factory for the app, one session per request
// (repositories run raw SQL through IQuery + SetResultTransformer)
builder.Services.AddSingleton(sp => NHibernateSessionFactory.Build(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddScoped(sp => sp.GetRequiredService<ISessionFactory>().OpenSession());

// Repositories
builder.Services.AddScoped<IPatientRepository, PatientRepository>();
builder.Services.AddScoped<IDoctorRepository, DoctorRepository>();
builder.Services.AddScoped<IPatientRegistryRepository, PatientRegistryRepository>();
builder.Services.AddScoped<ITestCatalogRepository, TestCatalogRepository>();
builder.Services.AddScoped<IMedicalTestRepository, MedicalTestRepository>();
builder.Services.AddScoped<IPatientReportRepository, PatientReportRepository>();

// Services
builder.Services.AddScoped<IPatientService, PatientService>();
builder.Services.AddScoped<IDoctorService, DoctorService>();
builder.Services.AddScoped<IPatientRegistryService, PatientRegistryService>();
builder.Services.AddScoped<ITestCatalogService, TestCatalogService>();
builder.Services.AddScoped<IMedicalTestService, MedicalTestService>();
builder.Services.AddScoped<IPatientReportService, PatientReportService>();

var app = builder.Build();

// Global exception handler - registered first so it wraps the whole pipeline
app.UseGlobalExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment() == false)
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Patient}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
