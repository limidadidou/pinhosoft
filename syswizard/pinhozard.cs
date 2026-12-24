using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Pinhosoft.SetupWizard
{
    class SetupAction
    {
        public string Titulo;
        public string Tipo; // MKDIR, WRITE, COPY, RUN, ENV
        public string Alvo;
        public string Extra;
        public bool Obrigatorio;
        public bool Selecionado;
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.Title = "Pinhosoft - Setup Installation Wizard";
            Console.WriteLine("============================================================");
            Console.WriteLine("        PINHOSOFT SETUP INSTALLATION WIZARD (C# 5.0)");
            Console.WriteLine("============================================================");
            Console.WriteLine();
            Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft PinhoZard Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
            string recipePath = args.Length > 0 ? args[0] : "instalacao.wizard";
            if (!File.Exists(recipePath))
            {
                CriarReceitaExemplo(recipePath);
                Console.WriteLine("Receita criada em: " + recipePath);
                Console.WriteLine("Edita esse ficheiro para definir o que o wizard faz e corre novamente.");
                Console.WriteLine();
                return;
            }

            string appName = "Pinhosoft Suite";
            string installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PinhosoftSuite"
            );
            List<SetupAction> acoes = new List<SetupAction>();

            CarregarReceita(recipePath, ref appName, ref installDir, acoes);

            // PASSO 1: Boas-vindas e pasta de destino
            Console.WriteLine("Bem-vindo ao assistente de instalacao do: " + appName);
            Console.WriteLine("Pasta atual de destino: " + installDir);
            Console.Write("Queres alterar a pasta de destino? (ENTER para manter ou escreve o caminho): ");
            string novaPasta = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(novaPasta))
            {
                installDir = novaPasta.Trim();
            }

            // PASSO 2: Seleção de passos opcionais
            Console.WriteLine();
            Console.WriteLine("--- Selecao de passos do Wizard ---");
            foreach (SetupAction acao in acoes)
            {
                if (acao.Obrigatorio)
                {
                    acao.Selecionado = true;
                    Console.WriteLine("[OBRIGATORIO] " + acao.Titulo);
                }
                else
                {
                    Console.Write("Instalar '" + acao.Titulo + "'? (S/n): ");
                    string resp = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
                    acao.Selecionado = (resp == "" || resp == "s" || resp == "sim" || resp == "y");
                }
            }

            // PASSO 3: Confirmação
            Console.WriteLine();
            Console.WriteLine("Destino final : " + installDir);
            Console.Write("Iniciar a instalacao agora? (S/n): ");
            string confirmar = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
            if (confirmar != "" && confirmar != "s" && confirmar != "sim" && confirmar != "y")
            {
                Console.WriteLine("Instalacao cancelada pelo utilizador.");
                return;
            }

            // PASSO 4: Execução com progresso
            Console.WriteLine();
            Console.WriteLine("--- A executar instalacao ---");
            int total = acoes.Count;
            int atual = 0;

            foreach (SetupAction acao in acoes)
            {
                atual++;
                if (!acao.Selecionado)
                {
                    MostrarProgresso(atual, total, "Ignorado: " + acao.Titulo);
                    continue;
                }

                MostrarProgresso(atual, total, acao.Titulo);
                try
                {
                    ExecutarAcao(acao, installDir);
                }
                catch (Exception ex)
                {
                    Console.WriteLine();
                    Console.WriteLine("[ERRO] " + acao.Titulo + " -> " + ex.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine("============================================================");
            Console.WriteLine("Instalacao de '" + appName + "' concluida!");
            Console.WriteLine("============================================================");
        }

        static void CarregarReceita(string path, ref string appName, ref string installDir, List<SetupAction> acoes)
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";"))
                    continue;

                if (line.StartsWith("APP=", StringComparison.OrdinalIgnoreCase))
                {
                    appName = line.Substring(4).Trim();
                }
                else if (line.StartsWith("DIR=", StringComparison.OrdinalIgnoreCase))
                {
                    installDir = ExpandirVariaveis(line.Substring(4).Trim(), installDir);
                }
                else if (line.StartsWith("STEP|", StringComparison.OrdinalIgnoreCase))
                {
                    // Formato: STEP|Obrigatorio(1/0)|Titulo|Tipo|Alvo|Extra
                    string[] p = line.Split(new char[] { '|' }, 6);
                    if (p.Length >= 5)
                    {
                        SetupAction a = new SetupAction();
                        a.Obrigatorio = p[1].Trim() == "1";
                        a.Selecionado = a.Obrigatorio;
                        a.Titulo = p[2].Trim();
                        a.Tipo = p[3].Trim().ToUpperInvariant();
                        a.Alvo = p[4].Trim();
                        a.Extra = p.Length >= 6 ? p[5].Trim() : "";
                        acoes.Add(a);
                    }
                }
            }
        }

        static void ExecutarAcao(SetupAction a, string installDir)
        {
            string alvo = ExpandirVariaveis(a.Alvo, installDir);
            string extra = ExpandirVariaveis(a.Extra, installDir);

            if (a.Tipo == "MKDIR")
            {
                Directory.CreateDirectory(alvo);
            }
            else if (a.Tipo == "WRITE")
            {
                string pasta = Path.GetDirectoryName(alvo);
                if (!string.IsNullOrEmpty(pasta))
                    Directory.CreateDirectory(pasta);

                string conteudo = extra.Replace("\\n", Environment.NewLine);
                File.WriteAllText(alvo, conteudo, Encoding.UTF8);
            }
            else if (a.Tipo == "COPY")
            {
                string pasta = Path.GetDirectoryName(extra);
                if (!string.IsNullOrEmpty(pasta))
                    Directory.CreateDirectory(pasta);

                File.Copy(alvo, extra, true);
            }
            else if (a.Tipo == "RUN")
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = alvo;
                psi.Arguments = extra;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process proc = Process.Start(psi))
                {
                    proc.WaitForExit();
                }
            }
            else if (a.Tipo == "ENV")
            {
                Environment.SetEnvironmentVariable(alvo, extra, EnvironmentVariableTarget.User);
            }
            else
            {
                throw new InvalidOperationException("Tipo de acao desconhecido: " + a.Tipo);
            }
        }

        static string ExpandirVariaveis(string texto, string installDir)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            return texto
                .Replace("{DIR}", installDir)
                .Replace("{DESKTOP}", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))
                .Replace("{DOCS}", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        }

        static void MostrarProgresso(int atual, int total, string mensagem)
        {
            int pct = total > 0 ? (atual * 100) / total : 100;
            Console.WriteLine(string.Format("[{0,3}%] ({1}/{2}) {3}", pct, atual, total, mensagem));
        }

        static void CriarReceitaExemplo(string path)
        {
            string exemplo =
                "# Configuracao do Setup Wizard\n" +
                "APP=Janouelas Tools & OS Kit\n" +
                "DIR={DOCS}\\JanouelasKit\n\n" +
                "# STEP|1/0|Titulo|Tipo|Alvo|Extra\n" +
                "STEP|1|Criar pasta principal|MKDIR|{DIR}| \n" +
                "STEP|1|Criar pasta de scripts|MKDIR|{DIR}\\scripts| \n" +
                "STEP|1|Gerar ficheiro de configuracao|WRITE|{DIR}\\config.ini|[Janouelas]\\nversao=1.0\\nmodo=padrao\n" +
                "STEP|0|Criar atalho de notas no Ambiente de Trabalho|WRITE|{DESKTOP}\\NotaJanouelas.txt|Criado pelo Setup Wizard do Janouelas Kit.\n" +
                "STEP|0|Registar variavel JANOUELAS_HOME|ENV|JANOUELAS_HOME|{DIR}\n";

            File.WriteAllText(path, exemplo, Encoding.UTF8);
        }
    }
}