using System;
namespace Elfodia
{
    namespace Elfoapi
    {
        public enum PresenteStat
        {
            entregado,
            naoentregado
        }
        public class ElfoSpeak
        {
            public string format(string name, string texto)
            {
                return "<" + name + "> " + texto;
            }
        }
        public class PaiNatalSpeak
        {
            public string format(string texto)
            {
                return "<Pai Natal>Ho ho ho, " + texto;
            }
        }
    }
}