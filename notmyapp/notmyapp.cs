using System;
using System.Diagnostics;
public class NotMyApp
{
    static void Main()
    {
        Console.Write("App: ");
        string app=Console.ReadLine();
        Process.Start("nc.exe", "localhost 2027 -c "+app);
    }
}