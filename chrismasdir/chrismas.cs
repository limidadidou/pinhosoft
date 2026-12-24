using System;
using Microsoft.Win32;

public class RegToCSharp
{
    static void Main()
    {
        const string basePath = @"Software\Classes\CLSID\{2919B509-A7FC-42EF-83CD-57CD788FCC7E}\shell";

        using (RegistryKey meuMenu = Registry.CurrentUser.CreateSubKey(basePath + @"\MeuMenu"))
        {
            if (meuMenu != null)
            {
                meuMenu.SetValue("MUIVerb", "Ferramentas", RegistryValueKind.String);
                meuMenu.SetValue("SubCommands", "cmd1;cmd2;cmd3", RegistryValueKind.String);
            }
        }

        using (RegistryKey cmd1 = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd3"))
        {
            if (cmd1 != null)
            {
                cmd1.SetValue("MUIVerb", "CMD", RegistryValueKind.String);
            }
        }

        using (RegistryKey cmd1Command = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd3\command"))
        {
            if (cmd1Command != null)
            {
                cmd1Command.SetValue(null, "cmd.exe", RegistryValueKind.String);
            }
        }

        using (RegistryKey cmd2 = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd2"))
        {
            if (cmd2 != null)
            {
                cmd2.SetValue("MUIVerb", "Calculadora", RegistryValueKind.String);
            }
        }

        using (RegistryKey cmd2Command = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd2\command"))
        {
            if (cmd2Command != null)
            {
                cmd2Command.SetValue(null, "calc.exe", RegistryValueKind.String);
            }
        }
        using (RegistryKey cmd3 = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd1"))
        {
            if (cmd3 != null)
            {
                cmd3.SetValue("MUIVerb", "Diser mensagem de natal", RegistryValueKind.String);
            }
        }

        using (RegistryKey cmd3Command = Registry.CurrentUser.CreateSubKey(basePath + @"\cmd1\command"))
        {
            if (cmd3Command != null)
            {
                cmd3Command.SetValue(null, "cmd.exe /c \"echo chrismas love&title chrismas&pause\"", RegistryValueKind.String);
            }
        }
        Console.WriteLine("Chaves de registo criadas com sucesso.");
    }
}