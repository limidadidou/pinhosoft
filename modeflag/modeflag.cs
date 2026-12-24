using System;
using System.Runtime.InteropServices;

public class Program
{
    [DllImport("kernel32.dll")]
    public static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll")]
    public static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll")]
    public static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    static void Main(string[] args)
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft ModeFlag Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
        if (args.Length < 2)
        {
            Console.WriteLine("Uso: app <select|mouse|echo|proc|vt> <on|off>");
            return;
        }

        string param = args[0].ToLowerInvariant();
        string estado = args[1].ToLowerInvariant();

        if (estado != "on" && estado != "off")
        {
            Console.WriteLine("Estado invalido. Usa 'on' ou 'off'.");
            return;
        }

        uint flag = 0;
        if (param == "select") flag = 0x0040u;
        else if (param == "mouse") flag = 0x0010u;
        else if (param == "echo") flag = 0x0004u;
        else if (param == "proc") flag = 0x0001u;
        else if (param == "vt") flag = 0x0200u;
        else
        {
            Console.WriteLine("Parametro desconhecido.");
            return;
        }

        IntPtr handle = GetStdHandle(-10);
        uint originalMode;
        if (!GetConsoleMode(handle, out originalMode)) return;

        uint mode = originalMode | 0x0080u;
        if (estado == "on")
        {
            mode |= flag;
        }
        else
        {
            mode &= ~flag;
        }

        SetConsoleMode(handle, mode);
        Console.WriteLine("Parametro '" + param + "' definido como '" + estado + "'. Prime ENTER para sair...");
        Console.ReadLine();
        SetConsoleMode(handle, originalMode);
    }
}