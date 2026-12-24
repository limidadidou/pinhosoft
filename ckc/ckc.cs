using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Pinhosoft.ChristmasKernelCreator
{
    class Program
    {
        private const int SectorSize = 512;
        private const int Floppy144TotalSectors = 2880; // 1.44 MB
        private const int MessageOffset = 0x20;       // Endereco 0x7C20 quando carregado em 0x7C00
        private const int MaxMessageBytes = 510 - MessageOffset - 1;

        static void Main(string[] args)
        {
            Console.Title = "Pinhosoft - Christmas Kernel Creator";

            Console.WriteLine("==================================================");
            Console.WriteLine("      PINHOSOFT - CHRISTMAS KERNEL CREATOR        ");
            Console.WriteLine("==================================================");
            Console.WriteLine("Cria imagens .IMG (1.44 MB) de boot para DOSBox.");
            Console.WriteLine();

            string mensagem = EscolherMensagem();
            string nomeImg = PedirNomeImagem();

            byte[] img = CriarImagemBoot(mensagem);
            File.WriteAllBytes(nomeImg, img);

            Console.WriteLine();
            Console.WriteLine("Imagem gerada com sucesso: " + Path.GetFullPath(nomeImg));
            Console.WriteLine("Tamanho: " + img.Length + " bytes (setor 0 com assinatura 0x55AA).");
            Console.WriteLine("Para testar no DOSBox:");
            Console.WriteLine("  ckopen.exe");

            PerguntarAbrirDosBox(nomeImg);
        }

        static string EscolherMensagem()
        {
            var presets = new Dictionary<string, string>
            {
                {
                    "1",
                    "========================================\r\n" +
                    "   PINHOSOFT - CHRISTMAS KERNEL (BOOT)  \r\n" +
                    "                  *                     \r\n" +
                    "                 / \\                    \r\n" +
                    "                / * \\                   \r\n" +
                    "               /_____\\                  \r\n" +
                    "                 | |                    \r\n" +
                    "   Feliz Natal e Bom Ano Novo!          \r\n" +
                    "========================================\r\n"
                },
                {
                    "2",
                    "*** PINHOSOFT SANTA OS ***\r\n" +
                    "Rota: Laponia -> Europa -> Casa\r\n" +
                    "Renas prontas e treno carregado!\r\n" +
                    "Ho Ho Ho! Feliz Natal!\r\n"
                },
                {
                    "3",
                    "PINHOSOFT CHRISTMAS BOOT\r\n" +
                    "Um Natal cheio de codigo a compilar\r\n" +
                    "e zero erros no boot!\r\n"
                }
            };

            Console.WriteLine("Escolhe um modelo de Natal ou escreve o teu:");
            Console.WriteLine("  [1] Árvore de Natal ASCII");
            Console.WriteLine("  [2] Trenó e Rota do Pai Natal");
            Console.WriteLine("  [3] Mensagem de Boas Festas");
            Console.WriteLine("  [4] Escrever mensagem personalizada");
            Console.Write("Opção (1-4, Enter para 1): ");

            string op = (Console.ReadLine() ?? "").Trim();
            if (string.IsNullOrEmpty(op))
            {
                op = "1";
            }

            if (presets.ContainsKey(op))
            {
                return presets[op];
            }

            if (op == "4")
            {
                Console.WriteLine("Escreve a mensagem (escreve uma linha vazia e prime Enter para terminar):");
                var sb = new StringBuilder();
                while (true)
                {
                    string linha = Console.ReadLine();
                    if (string.IsNullOrEmpty(linha))
                    {
                        break;
                    }
                    sb.AppendLine(linha);
                }

                string custom = sb.ToString();
                if (!string.IsNullOrEmpty(custom))
                {
                    return custom;
                }
            }

            return presets["1"];
        }

        static string PedirNomeImagem()
        {
            Console.Write("Nome do ficheiro .img (Enter para 'christmas_os.img'): ");
            string nome = (Console.ReadLine() ?? "").Trim();
            if (string.IsNullOrEmpty(nome))
            {
                nome = "christmas_os.img";
            }

            if (!nome.EndsWith(".img", StringComparison.OrdinalIgnoreCase))
            {
                nome += ".img";
            }

            return nome;
        }

        static byte[] CriarImagemBoot(string mensagem)
        {
            byte[] bootSector = new byte[SectorSize];

            // Codigo de maquina x86 (16-bit real mode) carregado em 0x7C00:
            //   FC              cld
            //   B8 03 00        mov ax, 0x0003   (modo texto 80x25, limpa ecra)
            //   CD 10           int 0x10
            //   BE 20 7C        mov si, 0x7C20   (aponta para a mensagem em MessageOffset)
            //   B4 0E           mov ah, 0x0E     (BIOS teletype output)
            //   B7 00           mov bh, 0x00     (pagina 0)
            // .loop:
            //   AC              lodsb
            //   84 C0           test al, al
            //   74 04           jz +4
            //   CD 10           int 0x10
            //   EB F7           jmp .loop
            // .halt:
            //   F4              hlt
            //   EB FD           jmp .halt
            byte[] stubCode = new byte[]
            {
                0xFC,
                0xB8, 0x03, 0x00,
                0xCD, 0x10,
                0xBE, 0x20, 0x7C,
                0xB4, 0x0E,
                0xB7, 0x00,
                0xAC,
                0x84, 0xC0,
                0x74, 0x04,
                0xCD, 0x10,
                0xEB, 0xF7,
                0xF4,
                0xEB, 0xFD
            };

            if (stubCode.Length > MessageOffset)
            {
                throw new InvalidOperationException("O stub de boot excede o offset da mensagem.");
            }

            Array.Copy(stubCode, 0, bootSector, 0, stubCode.Length);

            // Converte para ASCII (substitui caracteres fora de 0-127 por '?' para evitar caracteres inesperados na BIOS)
            byte[] ascii = Encoding.ASCII.GetBytes(SanitizarAscii(mensagem));
            int copiar = Math.Min(ascii.Length, MaxMessageBytes);
            Array.Copy(ascii, 0, bootSector, MessageOffset, copiar);
            bootSector[MessageOffset + copiar] = 0x00; // terminador nulo

            // Assinatura de setor de boot (0x55AA em little-endian nos bytes 510 e 511)
            bootSector[510] = 0x55;
            bootSector[511] = 0xAA;

            byte[] imagemCompleta = new byte[SectorSize * Floppy144TotalSectors];
            Array.Copy(bootSector, 0, imagemCompleta, 0, SectorSize);
            return imagemCompleta;
        }

        static string SanitizarAscii(string texto)
        {
            var sb = new StringBuilder(texto.Length);
            foreach (char c in texto)
            {
                if (c == '\r' || c == '\n' || (c >= 32 && c <= 126))
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('?');
                }
            }
            return sb.ToString();
        }

        static void PerguntarAbrirDosBox(string caminhoImg)
        {
            Console.Write("Queres abrir agora no DOSBox? (s/N): ");
            string resp = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
            if (resp != "s" && resp != "sim")
            {
                return;
            }
            Process.Start("ckopen.exe");
        }
    }
}