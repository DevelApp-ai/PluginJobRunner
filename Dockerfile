# JobRunner container image (built by .github/workflows/release.yml).
#
# The image is assembled from the prebuilt framework-dependent publish
# layout produced by CI (publish/container), so the build needs no NuGet
# credentials and no SDK inside the image layers.
#
# Configuration via environment variables:
#   ConnectionStrings__JobDatabase   PostgreSQL connection string
#   Database__AutoMigrate             "false" to disable startup auto-migration
#                                     (default true; PJR #31, see README)
#   Database__MigrateTimeoutSeconds    startup retry budget for migration (default 60)
#   JOBRUNNER_PLUGIN_DIRECTORY      plugin folder (set explicitly below to the
#                                   absolute container path /app/Plugins; issue #24)
#   JOBRUNNER_API_KEY               API key required on the ApiKey header of all API requests
#   JOBRUNNER_ALLOW_ANONYMOUS_HEALTH_PROBES  "true"/"1" to exempt /health* from the
#                                   API key check so Kubernetes probes work (default-off)
#   KubernetesJobExecutor__Enabled         "true" to let Quartz schedules create
#                                   batch/v1 Jobs on the cluster (default-off, org G4)
#   KubernetesJobExecutor__Image           container image the created Jobs run
#                                   (required when KubernetesJobExecutor__Enabled=true)
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY publish/container/ .
ENV ASPNETCORE_URLS=http://+:8080
# Explicit absolute plugin path so the container never depends on the
# relative default resolution (issue #24: v1.0.4 crashlooped on new Uri("Plugins")).
# The PluginDirectoryResolver (issue #21) makes relative values safe too; this
# pins the documented container contract in the image itself.
ENV JOBRUNNER_PLUGIN_DIRECTORY=/app/Plugins
EXPOSE 8080
ENTRYPOINT ["dotnet", "JobRunner.dll"]
