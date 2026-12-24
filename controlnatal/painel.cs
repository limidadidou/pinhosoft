using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PainelControloApp
{
    class Program
    {
        // GUID único para identificar a sua aplicação no Painel de Controlo
        private const string AppGuid = "{6C0A94DC-B7EC-4B52-8C3C-183B2EA80DA1}";
        private const string AppName = "Pinhosoft Pannel";
        private const string AppTooltip = "Clicka aqui para ver o controlnatal";

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0].ToLower() == "/registar")
            {
                RegistrarNoPainel();
                return;
            }

            if (args.Length > 0 && args[0].ToLower() == "/remover")
            {
                RemoverDoPainel();
                return;
            }

            // Interface que abre quando o utilizador clica no ícone no Painel de Controlo
            Application.EnableVisualStyles();
            MessageBox.Show(
                "Feliz natal!!!",
                AppName,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }

        static void RegistrarNoPainel()
        {
            try
            {
                string exePath = Application.ExecutablePath;

                // 1. Criar a entrada CLSID do objeto
                string clsidPath = @"SOFTWARE\Classes\CLSID\" + AppGuid;
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(clsidPath))
                {
                    key.SetValue("", AppName);
                    key.SetValue("InfoTip", AppTooltip);
                    // Categoria 8 = Programas (para aparecer exatamente onde o Java aparece)
                    key.SetValue("System.ControlPanel.Category", "9", RegistryValueKind.String);
                }

                // 2. Definir o ícone (usa o ícone embutido no próprio .exe)
                using (RegistryKey iconKey = Registry.LocalMachine.CreateSubKey(clsidPath + @"\DefaultIcon"))
                {
                    iconKey.SetValue("", exePath + ",0");
                }

                // 3. Definir o comando a executar ao clicar
                using (RegistryKey cmdKey = Registry.LocalMachine.CreateSubKey(clsidPath + @"\Shell\Open\Command"))
                {
                    cmdKey.SetValue("", "\"" + exePath + "\"");
                }

                // 4. Adicionar o CLSID ao NameSpace do Painel de Controlo
                string nsPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\ControlPanel\NameSpace\" + AppGuid;
                using (RegistryKey nsKey = Registry.LocalMachine.CreateSubKey(nsPath))
                {
                    nsKey.SetValue("", AppName);
                }

                MessageBox.Show("Registado com sucesso! Abra o Painel de Controlo > Programas.", "Sucesso", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Erro: Execute este comando como Administrador.", "Permissao Negada", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static void RemoverDoPainel()
        {
            try
            {
                Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\CLSID\" + AppGuid, false);
                Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\ControlPanel\NameSpace\" + AppGuid, false);
                MessageBox.Show("Removido do Painel de Controlo.", "Removido", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show("Erro: Execute como Administrador.", "Permissão Negada", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}