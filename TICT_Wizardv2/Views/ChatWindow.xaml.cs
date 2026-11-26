using Microsoft.VisualStudio.Extensibility.UI;
using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models.ViewModels;

namespace TICT_Wizardv2.Views
{
    internal class ChatWindow : RemoteUserControl
    {
        public ChatWindow() : base(dataContext: new ChatViewModel())
        {
        }
    }
}
