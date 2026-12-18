using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Server
{
    internal class PollingServer
    {
        private class Veza
        {
            public Socket Uticnica;

            public List<byte> PrimljeniPodaci =
                new List<byte>();

            public Queue<byte[]> PorukeZaSlanje =
                new Queue<byte[]>();

            public int PoslatoBajtova;
        }

        private Dictionary<int, Veza> veze =
            new Dictionary<int, Veza>();

        public PollingServer(
            Dictionary<int, Socket> tcpKlijenti)
        {
            foreach (var klijent in tcpKlijenti)
            {
                klijent.Value.Blocking = false;

                veze.Add(klijent.Key, new Veza
                {
                    Uticnica = klijent.Value
                });
            }
        }

        public void Pokreni(
            Action<int, string> obradiPoruku)
        {
            byte[] buffer = new byte[1024];

            Console.WriteLine("Polling model je pokrenut.");

            while (veze.Count > 0)
            {
                List<int> idIgraca =
                    new List<int>(veze.Keys);

                foreach (int id in idIgraca)
                {
                    Veza veza = veze[id];

                    try
                    {
                        if (veza.Uticnica.Poll(
                            0, SelectMode.SelectRead))
                        {
                            int primljeno =
                                veza.Uticnica.Receive(buffer);

                            if (primljeno == 0)
                            {
                                Diskonektuj(id);
                                continue;
                            }

                            for (int i = 0;
                                i < primljeno; i++)
                            {
                                if (buffer[i] == (byte)'\n')
                                {
                                    string poruka =
                                        Encoding.UTF8.GetString(
                                            veza.PrimljeniPodaci
                                            .ToArray());

                                    veza.PrimljeniPodaci.Clear();

                                    obradiPoruku(id, poruka);
                                }
                                else
                                {
                                    veza.PrimljeniPodaci.Add(
                                        buffer[i]);

                                    if (veza.PrimljeniPodaci
                                        .Count > 65536)
                                    {
                                        Diskonektuj(id);
                                        break;
                                    }
                                }
                            }
                        }

                        if (!veze.ContainsKey(id))
                        {
                            continue;
                        }

                        if (veza.PorukeZaSlanje.Count > 0 &&
                            veza.Uticnica.Poll(
                                0, SelectMode.SelectWrite))
                        {
                            byte[] podaci =
                                veza.PorukeZaSlanje.Peek();

                            int poslato = veza.Uticnica.Send(
                                podaci,
                                veza.PoslatoBajtova,
                                podaci.Length -
                                veza.PoslatoBajtova,
                                SocketFlags.None);

                            if (poslato == 0)
                            {
                                Diskonektuj(id);
                                continue;
                            }

                            veza.PoslatoBajtova += poslato;

                            if (veza.PoslatoBajtova ==
                                podaci.Length)
                            {
                                veza.PorukeZaSlanje.Dequeue();

                                veza.PoslatoBajtova = 0;
                            }
                        }
                    }
                    catch (SocketException ex)
                    {
                        if (ex.SocketErrorCode !=
                            SocketError.WouldBlock)
                        {
                            Diskonektuj(id);
                        }
                    }
                }

                Thread.Sleep(10);
            }

            Console.WriteLine(
                "Svi igraci su prekinuli konekciju.");
        }

        public void Posalji(int id, string poruka)
        {
            if (veze.ContainsKey(id))
            {
                byte[] podaci =
                    Encoding.UTF8.GetBytes(poruka + "\n");

                veze[id].PorukeZaSlanje.Enqueue(podaci);
            }
        }

        private void Diskonektuj(int id)
        {
            veze[id].Uticnica.Close();

            veze.Remove(id);

            Console.WriteLine(
                "Igrac " + id + " je diskonektovan.");
        }
    }
}