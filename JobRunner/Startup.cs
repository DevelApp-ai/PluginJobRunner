using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Versioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using DevelApp.RuntimePluggableClassFactory;
using DevelApp.RuntimePluggableClassFactory.Async;
using DevelApp.RuntimePluggableClassFactory.Interface;
using DevelApp.RuntimePluggableClassFactory.Caching;
using DevelApp.RuntimePluggableClassFactory.FilePlugin;
using DevelApp.RuntimePluggableClassFactory.Resilience;
using DevelApp.RuntimePluggableClassFactory.Security;
using DevelApp.RuntimePluggableClassFactory.SemanticVersioning;
using PluginInterface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using JobExecutorModel;
using Serilog;
using System.Text.Json.Serialization;
using JobRunner.ApiSecurity;
using FluentValidation;
using System.IO;
using Quartz;
using JobRunner.HealthChecks;
using JobRunner.Database;
using JobRunner.JobExecutionFactory;
using JobRunner.Validation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Quartz.Impl;
using Quartz.Spi;
using JobRunner.Quartz;
using JobRunner.Operator;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace JobRunner
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddHttpContextAccessor();

            // Add API versioning
            services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new Microsoft.AspNetCore.Mvc.ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
                options.ApiVersionReader = ApiVersionReader.Combine(
                    new QueryStringApiVersionReader("api-version"),
                    new HeaderApiVersionReader("X-API-Version"));
            });

            services.AddVersionedApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

            services.AddControllers().AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
            });
            services.AddValidatorsFromAssemblyContaining<PostJobRequestValidator>();

            #region Rate Limiting

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddFixedWindowLimiter("api", opt =>
                {
                    opt.PermitLimit = 100;
                    opt.Window = TimeSpan.FromMinutes(1);
                });
            });

            #endregion

            #region Plugin Integration

            // Configure plugin directory with the documented precedence
            // (env var wins, then config, then ./Plugins default); always
            // resolved to an absolute path so the plugin loader URI is valid
            // (issue #21).
            var pluginDirectory = JobRunner.PluginDirectoryResolver.Resolve(
                Environment.GetEnvironmentVariable(JobRunner.PluginDirectoryResolver.EnvironmentVariable),
                Configuration.GetValue<string>(JobRunner.PluginDirectoryResolver.ConfigKey));

            // Ensure plugin directory exists
            if (!Directory.Exists(pluginDirectory))
            {
                Directory.CreateDirectory(pluginDirectory);
            }

            // Setup plugin security validator
            var securitySettings = new PluginSecuritySettings
            {
                RequireDigitalSignature = Configuration.GetValue<bool>("PluginSecurity:RequireDigitalSignature") || false,
                MaxAssemblySizeBytes = Configuration.GetValue("PluginSecurity:MaxAssemblySizeBytes", 10 * 1024 * 1024),
                AllowedExtensions = Configuration.GetSection("PluginSecurity:AllowedExtensions").Get<HashSet<string>>() 
                    ?? new HashSet<string> { ".dll" }
            };
            var securityValidator = new DefaultPluginSecurityValidator(securitySettings);

            // ========================================================================
            // Basic Plugin Loader and Factory
            // ========================================================================
            
            // File plugin loader - the foundation
            var filePluginLoader = new FilePluginLoader<IJobExecutor>(
                new Uri(pluginDirectory), 
                securityValidator);
            
            services.AddSingleton<IPluginLoader<IJobExecutor>>(filePluginLoader);
            services.AddSingleton<IPluginSecurityValidator>(securityValidator);

            // ========================================================================
            // Async Plugin Loader - for non-blocking plugin loading
            // ========================================================================
            
            var asyncPluginLoader = new AsyncPluginLoader<IJobExecutor>(filePluginLoader);
            // RPCF 2.1.x ships no IAsyncPluginLoader interface; register the concrete async loader instead.
            services.AddSingleton<AsyncPluginLoader<IJobExecutor>>(asyncPluginLoader);

            // Async factory - wraps the async loader
            services.AddSingleton<AsyncPluginClassFactory<IJobExecutor>>(provider =>
                new AsyncPluginClassFactory<IJobExecutor>(asyncPluginLoader));

            // ========================================================================
            // Cached Plugin Factory - for performance optimization
            // ========================================================================
            
            var cacheSettings = Configuration.GetSection("PluginCache");
            var poolSize = cacheSettings.GetValue("PoolSize", 10);
            var enableCaching = cacheSettings.GetValue("EnableInstanceCaching", true);
            
            services.AddSingleton<CachedPluginClassFactory<IJobExecutor>>(provider =>
                new CachedPluginClassFactory<IJobExecutor>(
                    filePluginLoader,
                    retainOldVersions: 2,
                    poolSize: poolSize,
                    enableInstanceCaching: enableCaching));

            // ========================================================================
            // Resilient Plugin Factory - for fault tolerance
            // ========================================================================
            
            var resilienceSettings = Configuration.GetSection("PluginResilience");
            var circuitBreakerOptions = new CircuitBreakerOptions
            {
                FailureThreshold = resilienceSettings.GetValue("CircuitBreaker:FailureThreshold", 5),
                ResetTimeout = TimeSpan.FromSeconds(resilienceSettings.GetValue("CircuitBreaker:ResetTimeoutSeconds", 30)),
                HalfOpenTestTimeout = TimeSpan.FromSeconds(resilienceSettings.GetValue("CircuitBreaker:HalfOpenTestTimeoutSeconds", 10))
            };
            
            var retryPolicyOptions = new RetryPolicyOptions
            {
                MaxRetries = resilienceSettings.GetValue("RetryPolicy:MaxRetries", 3),
                InitialDelay = TimeSpan.FromMilliseconds(resilienceSettings.GetValue("RetryPolicy:InitialDelayMs", 100)),
                MaxDelay = TimeSpan.FromSeconds(resilienceSettings.GetValue("RetryPolicy:MaxDelaySeconds", 30)),
                BackoffMultiplier = resilienceSettings.GetValue("RetryPolicy:BackoffMultiplier", 2.0)
            };
            
            services.AddSingleton<ResilientPluginClassFactory<IJobExecutor>>(provider =>
                new ResilientPluginClassFactory<IJobExecutor>(
                    filePluginLoader,
                    retainOldVersions: 2,
                    circuitBreakerOptions: circuitBreakerOptions,
                    retryPolicyOptions: retryPolicyOptions));

            // ========================================================================
            // Typed Plugin Factories - for type-safe execution
            // ========================================================================

            // Typed loader for the IJobExecutor<TInput, TOutput> shape (PJR #35):
            // the typed factory below requires an IPluginLoader for its closed
            // generic plugin interface. Without this registration the factory
            // singleton cannot be constructed, and because JobsController takes
            // it as a constructor dependency, EVERY api/Jobs request failed with
            // an empty-body HTTP 500 before reaching the action - including the
            // documented 400 PluginNotFound path (suite 15 rig run 2026-12-03).
            // The typed loader scans the same plugin directory as the basic one,
            // so a typed plugin (e.g. MergeSortGeneric in module SortArray) is
            // discovered by both.
            var typedFilePluginLoader = new FilePluginLoader<IJobExecutor<MergeSortInput, MergeSortOutput>>(
                new Uri(pluginDirectory),
                securityValidator);
            services.AddSingleton(typedFilePluginLoader);
            services.AddSingleton<IPluginLoader<IJobExecutor<MergeSortInput, MergeSortOutput>>>(typedFilePluginLoader);

            // Rejection visibility (PJR #40): track plugin files rejected by
            // security validation so the seeding service can log an ERROR
            // summary and the plugin-loader health check can report Degraded
            // with the rejection list, instead of every dispatch silently
            // answering 400 PluginNotFound for the affected executors.
            var pluginValidationFailureState = new PluginValidationFailureState(
                filePluginLoader,
                typedFilePluginLoader);
            services.AddSingleton(pluginValidationFailureState);

            // Register typed factory for type-safe job executors
            services.AddSingleton<TypedPluginClassFactory<IJobExecutor<MergeSortInput, MergeSortOutput>, MergeSortInput, MergeSortOutput>>();

            // Also register the basic plugin factory for backward compatibility
            services.AddSingleton<PluginClassFactory<IJobExecutor>>(provider =>
                provider.GetRequiredService<ResilientPluginClassFactory<IJobExecutor>>());

            #endregion

            #region Swagger

            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "JobRunner API", Version = "v1" });
                c.SwaggerDoc("v2", new OpenApiInfo { Title = "JobRunner API", Version = "v2" });

                var filePath = Path.Combine(System.AppContext.BaseDirectory, "JobRunner.xml");
                c.IncludeXmlComments(filePath);

                c.AddSecurityDefinition("ApiKey",
                    new OpenApiSecurityScheme
                    {
                        In = ParameterLocation.Header,
                        Description = "Enter the ApiKey for access",
                        Name = "ApiKey",
                        Type = SecuritySchemeType.ApiKey
                    });
                c.OperationFilter<ApiKeyRequirementsOperationFilter>();

                // Add API versioning support
                c.OperationFilter<SwaggerDefaultValues>();
            });

            #endregion

            #region Database

            var connectionString = Configuration.GetConnectionString("JobDatabase");
            services.AddDbContext<JobDbContext>(options =>
                    // PostgreSQL (Npgsql) is the persistence provider (PJR #29, decision
                    // 2026-11-29). SQL Server is no longer supported for the Jobs store.
                    options.UseNpgsql(connectionString));

            // Automatic migration (PJR #31; Lars 2026-11-30): on by default,
            // opt-out Database:AutoMigrate=false. The hosted service below runs
            // it once at host startup (fail-fast: unreachable PostgreSQL fails
            // the startup after Database:MigrateTimeoutSeconds of retries).
            var databaseOptions = Configuration.GetSection(DatabaseOptions.ConfigSection)
                .Get<DatabaseOptions>() ?? new DatabaseOptions();
            services.AddSingleton(databaseOptions);
            services.AddScoped<IJobDatabaseMigrator, JobDatabaseMigrator>();

            #endregion

            #region Quartz

            services.AddSingleton<IJobFactory, SingletonJobFactory>();
            services.AddSingleton<ISchedulerFactory, StdSchedulerFactory>();

            // Debug start
            services.AddSingleton<HelloWorldJob>();
            services.AddSingleton(new JobSchedule(
                jobType: typeof(HelloWorldJob),
                cronExpression: "0/5 * * * * ?")); // run every 5 seconds

            #region Health Checks

            // "ready": database availability gates rollout (readiness probes).
            // "live": process/scheduler/plugin state only (liveness probes), so a
            // database outage does not fail liveness and trigger a restart loop.
            // /health/live and /health/ready are mapped per tag; /health keeps the
            // full aggregate for backwards compatibility.
            services.AddHealthChecks()
                .AddDbContextCheck<JobDbContext>("Database", tags: new[] { "ready" })
                .AddCheck<DatabaseHealthCheck>("Database Extended", tags: new[] { "ready" })
                .AddCheck<QuartzHealthCheck>("Quartz Scheduler", tags: new[] { "live" })
                .AddCheck<PluginLoaderHealthCheck>("Plugin Loader", tags: new[] { "live" });

            #endregion
            // Debug end

            // Migration first: hosted services start in registration order, and
            // the Quartz jobs below write Job rows, so the schema must exist before
            // the scheduler fires (PJR #31). The seeding service runs after
            // migration and before the scheduler so dispatched jobs find their
            // executors from the first trigger (PJR #35).
            services.AddHostedService<DatabaseMigrationService>();

            services.AddHostedService<PluginFactorySeedingService>();

            services.AddHostedService<QuartzHostedService>();

            #endregion

            #region Kubernetes job executor (PJR #19; default-off per org G4)

            // Quartz schedules materialize as batch/v1 Jobs on the target cluster
            // and status is reported back into the shared job record. The whole
            // module is opt-in: with Enabled=false nothing is registered.
            var kubernetesJobOptions = Configuration
                .GetSection(JobRunner.Kubernetes.KubernetesJobExecutorOptions.ConfigSection)
                .Get<JobRunner.Kubernetes.KubernetesJobExecutorOptions>()
                ?? new JobRunner.Kubernetes.KubernetesJobExecutorOptions();
            services.AddSingleton(kubernetesJobOptions);

            if (kubernetesJobOptions.Enabled)
            {
                if (string.IsNullOrWhiteSpace(kubernetesJobOptions.Image))
                {
                    throw new InvalidOperationException(
                        "KubernetesJobExecutor:Image is required when KubernetesJobExecutor:Enabled is true.");
                }

                // Workload-scoped target cluster: in-cluster service account by
                // default, or the kubeconfig path/context carried with the
                // workload definition for cross-cluster moves.
                var kubernetesConfig = string.IsNullOrWhiteSpace(kubernetesJobOptions.KubeConfigPath)
                    ? k8s.KubernetesClientConfiguration.BuildDefaultConfig()
                    : k8s.KubernetesClientConfiguration.BuildConfigFromConfigFile(
                        kubernetesJobOptions.KubeConfigPath, kubernetesJobOptions.KubeContext);
                var kubernetesClient = new k8s.Kubernetes(kubernetesConfig);
                services.AddSingleton<k8s.IKubernetes>(kubernetesClient);
                services.AddSingleton<JobRunner.Kubernetes.IKubernetesCluster>(sp =>
                    new JobRunner.Kubernetes.KubernetesClusterClient(sp.GetRequiredService<k8s.IKubernetes>()));
                services.AddSingleton<JobRunner.Kubernetes.IKubernetesJobDispatcher,
                    JobRunner.Kubernetes.KubernetesJobDispatcher>();
                services.AddSingleton<JobRunner.Kubernetes.KubernetesEmitJob>();
                services.AddScoped<JobRunner.Kubernetes.KubernetesJobRecordStore>();
                services.AddHostedService<JobRunner.Kubernetes.KubernetesJobStatusMonitor>();
                services.AddSingleton(new JobSchedule(
                    jobType: typeof(JobRunner.Kubernetes.KubernetesEmitJob),
                    cronExpression: kubernetesJobOptions.EmitCronExpression));
            }

            #endregion
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env, IApiVersionDescriptionProvider provider)
        {
            if (env.IsDevelopment())
            {
                // Database schema is created/migrated automatically at startup by
                // DatabaseMigrationService (PJR #31), uniformly for all environments.
                // EnsureCreated is gone by design: a schema it creates carries no
                // __EFMigrationsHistory and bricks the next Migrate() call.
                app.UseDeveloperExceptionPage();
                app.UseSwagger();
                app.UseSwaggerUI(c =>
                {
                    foreach (var description in provider.ApiVersionDescriptions)
                    {
                        c.SwaggerEndpoint($"/swagger/{description.GroupName}/swagger.json", 
                            $"JobRunner API {description.GroupName}");
                    }
                });
            }
            else
            {
                // Production/test: same automatic startup migration (PJR #31);
                // external migration is only needed with AutoMigrate=false.
            }

            app.UseHttpsRedirection();

            app.UseRouting();

            app.UseAuthorization();

            app.UseMiddleware<OperatorUiMiddleware>();
            app.UseMiddleware<ReverseProxyAuthenticationMiddleware>();
            app.UseMiddleware<ApiKeyMiddleware>();
            app.UseRateLimiter();

            // The shell is reachable only after the flag, trusted-proxy identity,
            // existing API key and rate-limit checks have all succeeded.
            app.UseMiddleware<OperatorShellMiddleware>();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();

                // Liveness: process + Quartz scheduler + plugin loader only.
                // Stays green during a database outage so kubelet does not restart the pod.
                endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
                {
                    Predicate = registration => registration.Tags.Contains("live")
                });

                // Readiness: database availability. Fails (503) while PostgreSQL is unreachable.
                endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
                {
                    Predicate = registration => registration.Tags.Contains("ready")
                });

                // Full aggregate (liveness + readiness), kept for backwards compatibility.
                endpoints.MapHealthChecks("/health");
            });
        }
    }

    /// <summary>
    /// Operation filter to add API version information to Swagger
    /// </summary>
    public class SwaggerDefaultValues : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var apiDescription = context.ApiDescription;

            operation.Deprecated |= apiDescription.IsDeprecated();

            foreach (var responseType in apiDescription.SupportedResponseTypes)
            {
                // ApiResponseType has no Description property; use a static,
                // status-code derived description (standard versioning filter pattern).
                var responseKey = responseType.IsDefaultResponse
                    ? "default"
                    : responseType.StatusCode.ToString();
                operation.Responses.TryAdd(responseKey,
                    new OpenApiResponse { Description = $"HTTP {responseKey}" });
            }

            if (operation.Parameters == null)
                operation.Parameters = new List<OpenApiParameter>();

            // Add API version parameter
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "api-version",
                In = ParameterLocation.Query,
                Description = "API version",
                Required = false,
                Schema = new OpenApiSchema { Type = "string" }
            });
        }
    }

    /// <summary>
    /// Interface for async plugin loader (for DI)
    /// </summary>
    public interface IAsyncPluginLoader<T> : IPluginLoader<T> where T : IPluginClass
    {
        bool IsInitialLoadComplete { get; }
        Task InitialLoadTask { get; }
    }
}
