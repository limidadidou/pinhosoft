using System;
using System.IO;
using System.Xml;
using Newtonsoft.Json;
public class JsonToXml
{
    static void Main(string[] args)
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft JsonToXml Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
        if (args.Length != 2)
        {
            Console.WriteLine("Syntax: jsontoxml file.json file.xml");
            return;
        }
        File.WriteAllText(args[1], JsonConvert.DeserializeXmlNode(File.ReadAllText(args[0]), "Root", writeArrayAttribute: false).OuterXml);
    }
}