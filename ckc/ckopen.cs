using System;
using System.Diagnostics;
public class Program
{
    static void Main()
    {
        Console.WriteLine("RUN your program!!!");
        Console.Write("Name: ");
        string name = Console.ReadLine();
        Process.Start("D:\\DOSBox-0.74-3\\DOSBox.exe", "-c \"mount l D:/pinhosoft/msdos\" -c \"l:\" -c \"boot "+name+".img\"");
    }
}