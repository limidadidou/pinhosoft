using System;
using System.Diagnostics;
public class Program
{
    static void Main()
    {
        Console.WriteLine("RUN natal.img!!!");
        Console.ReadKey(true);
        Process.Start("D:\\DOSBox-0.74-3\\DOSBox.exe", "-c \"mount l D:/pinhosoft/nataload\" -c \"l:\" -c \"boot natal.img\"");
    }
}