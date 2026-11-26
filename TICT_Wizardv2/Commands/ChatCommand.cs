using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Shell;
using System;
using System.Collections.Generic;
using System.Text;

namespace TICT_Wizardv2.Commands
{
    [VisualStudioContribution]
    internal class ChatCommand : Command
    {
        public ChatCommand(
            VisualStudioExtensibility extensibility)
            : base(extensibility)
        {
        }

        public override CommandConfiguration CommandConfiguration =>
            new("%TICT_Wizardv2.Commands.ChatCommand.DisplayName%")
            {
                Placements = new[]
                {
                CommandPlacement.KnownPlacements.ViewOtherWindowsMenu
                }
            };

        public override async Task ExecuteCommandAsync(
            IClientContext context,
            CancellationToken cancellationToken)
        {
            try
            {
                await this.Extensibility.Shell().ShowPromptAsync(
                    "Chat-commando gestart",
                    PromptOptions.OK,
                    cancellationToken);

                await this.Extensibility.Shell()
                    .ShowToolWindowAsync<ChatToolWindow>(
                        activate: true,
                        cancellationToken);
            }
            catch (Exception exception)
            {
                await this.Extensibility.Shell().ShowPromptAsync(
                    $"Het TICT-chatvenster kon niet worden geopend: {exception.Message}",
                    PromptOptions.OK,
                    cancellationToken);
            }
        }
    }
}

