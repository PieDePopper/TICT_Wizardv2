
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;
using TICT_Wizardv2.Services.EmbeddingService;

namespace TICT_Wizardv2
{
    [VisualStudioContribution]
    internal class ExtensionEntrypoint : Extension
    {
        public override ExtensionConfiguration ExtensionConfiguration => new()
        {
            Metadata = new(
                id: "TICT_Wizardv2.aefab2e0-e9e0-47ec-b7cd-9aad11ce1db4",
                version: this.ExtensionAssemblyVersion,
                publisherName: "Publisher name",
                displayName: "TICT_Wizardv2",
                description: "Extension description"),
        };

        protected override void InitializeServices(
            IServiceCollection serviceCollection)
        {
            base.InitializeServices(serviceCollection);
            serviceCollection.AddSingleton<IEmbeddingService, EmbeddingService>();
        }
    }
}
