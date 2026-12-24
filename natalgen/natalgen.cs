using System;
using System.IO;
using System.Text;

class BootGenerator
{
    static void Main()
    {
        byte[] sector = new byte[512];

        // Código de máquina x86 (16-bit real mode) que limpa o ecrã (INT 10h, AH=00h, AL=03h)
        // e escreve uma string terminada em 0 via INT 10h (AH=0Eh, BH=00h) a partir de 0x7C20:
        //   FC              cld
        //   B8 03 00        mov ax, 0x0003
        //   CD 10           int 0x10
        //   BE 20 7C        mov si, 0x7C20
        //   B4 0E           mov ah, 0x0E
        //   B7 00           mov bh, 0x00
        // .loop:
        //   AC              lodsb
        //   84 C0           test al, al
        //   74 04           jz +4
        //   CD 10           int 0x10
        //   EB F7           jmp .loop
        // .halt:
        //   F4              hlt
        //   EB FD           jmp .halt
        byte[] code = new byte[]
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

        Array.Copy(code, 0, sector, 0, code.Length);

        // Coloca a mensagem no offset 0x20 (endereço 0x7C20 quando carregado em 0x7C00)
        string msg = "PINHOSOFT - NATAL OS (sem assembly!)\r\nFeliz Natal!\r\n";
        byte[] msgBytes = Encoding.ASCII.GetBytes(msg);
        Array.Copy(msgBytes, 0, sector, 0x20, Math.Min(msgBytes.Length, 510 - 0x20 - 1));
        sector[0x20 + Math.Min(msgBytes.Length, 510 - 0x20 - 1)] = 0x00;

        // Assinatura de boot obrigatória nos bytes 510 e 511
        sector[510] = 0x55;
        sector[511] = 0xAA;

        // Cria imagem de disquete de 1,44 MB (2880 setores * 512 bytes)
        byte[] img = new byte[512 * 2880];
        Array.Copy(sector, 0, img, 0, 512);
        File.WriteAllBytes("natal.img", img);

        Console.WriteLine("Imagem natal.img criada com sucesso!");
    }
}