using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Common;

namespace Server
{
    internal class Program
    {
        static void Main(string[] args)
        {
            int brojIgraca;

            Console.WriteLine(
                "=== POTAPANJE PODMORNICA ===");

            Console.Write("Unesite broj igraca: ");

            while (!int.TryParse(Console.ReadLine(),
                out brojIgraca) || brojIgraca < 2)
            {
                Console.Write("Unesite najmanje 2 igraca: ");
            }

            IPAddress ipAdresa = IPAddress.Loopback;

            // UDP komunikacija

            Socket udpSocket = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Dgram,
                ProtocolType.Udp);

            IPEndPoint serverEP = new IPEndPoint(
                ipAdresa,
                MreznePostavke.UdpPort);

            udpSocket.Bind(serverEP);

            List<IPEndPoint> prijavljeniIgraci =
                new List<IPEndPoint>();

            byte[] buffer = new byte[1024];

            Console.WriteLine("UDP server je pokrenut.");
            Console.WriteLine("Adresa servera: " + serverEP);
            Console.WriteLine("Cekanje na prijave...");

            while (prijavljeniIgraci.Count < brojIgraca)
            {
                EndPoint klijentEP = new IPEndPoint(
                    IPAddress.Any, 0);

                int primljeno = udpSocket.ReceiveFrom(
                    buffer, ref klijentEP);

                string poruka = Encoding.UTF8.GetString(
                    buffer, 0, primljeno);

                IPEndPoint igracEP =
                    (IPEndPoint)klijentEP;

                if (poruka == MreznePostavke.Prijava &&
                    !prijavljeniIgraci.Contains(igracEP))
                {
                    prijavljeniIgraci.Add(igracEP);

                    Console.WriteLine(
                        "Prijavio se igrac " +
                        prijavljeniIgraci.Count);

                    Console.WriteLine(
                        "Adresa igraca: " + igracEP);
                }
            }

            Console.WriteLine("Svi igraci su prijavljeni.");

            // Kreiranje TCP serverske uticnice

            Socket tcpServer = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Stream,
                ProtocolType.Tcp);

            IPEndPoint tcpEP = new IPEndPoint(
                ipAdresa,
                MreznePostavke.TcpPort);

            tcpServer.Bind(tcpEP);
            tcpServer.Listen(brojIgraca);

            Console.WriteLine("TCP server je pokrenut.");
            Console.WriteLine("TCP adresa: " + tcpEP);

            // Slanje TCP podataka preko UDP-a

            for (int i = 0; i < prijavljeniIgraci.Count; i++)
            {
                string odgovor =
                    MreznePostavke.Konekcija + "|" +
                    ipAdresa + "|" +
                    MreznePostavke.TcpPort + "|" +
                    (i + 1);

                byte[] podaci =
                    Encoding.UTF8.GetBytes(odgovor);

                udpSocket.SendTo(
                    podaci, prijavljeniIgraci[i]);

                Console.WriteLine(
                    "Podaci poslati igracu " + (i + 1));
            }

            udpSocket.Close();

            Console.WriteLine("UDP prijava je zavrsena.");

            // Unos pravila igre

            int dimenzijaTable;

            Console.Write("Unesite dimenziju table: ");

            while (!int.TryParse(Console.ReadLine(),
                out dimenzijaTable) || dimenzijaTable < 4)
            {
                Console.Write("Unesite dimenziju >= 4: ");
            }

            int brojPromasaja;

            Console.Write(
                "Unesite dozvoljeni broj promasaja: ");

            while (!int.TryParse(Console.ReadLine(),
                out brojPromasaja) || brojPromasaja < 1)
            {
                Console.Write("Unesite pozitivan broj: ");
            }

            // Prihvatanje TCP konekcija

            Dictionary<int, Socket> tcpKlijenti =
                new Dictionary<int, Socket>();

            Console.WriteLine(
                "Cekanje na TCP konekcije...");

            while (tcpKlijenti.Count < brojIgraca)
            {
                Socket klijentSocket = tcpServer.Accept();

                try
                {
                    klijentSocket.ReceiveTimeout = 10000;

                    string poruka =
                        TcpPoruke.Primi(klijentSocket);

                    string[] delovi = poruka.Split('|');

                    int id;

                    if (delovi.Length == 2 &&
                        delovi[0] ==
                        MreznePostavke.Identifikacija &&
                        int.TryParse(delovi[1], out id) &&
                        id >= 1 && id <= brojIgraca &&
                        !tcpKlijenti.ContainsKey(id))
                    {
                        klijentSocket.ReceiveTimeout = 0;

                        tcpKlijenti.Add(id, klijentSocket);

                        Console.WriteLine(
                            "TCP povezan igrac " + id);
                    }
                    else
                    {
                        klijentSocket.Close();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(
                        "Greska pri povezivanju: " +
                        ex.Message);

                    klijentSocket.Close();
                }
            }

            tcpServer.Close();

            Console.WriteLine(
                "Svi igraci su povezani preko TCP-a.");

            // Slanje pravila igre

            string pravila =
                "Velicina table je " +
                dimenzijaTable + "x" + dimenzijaTable +
                ", posaljite brojevne vrednosti koje " +
                "predstavljaju polja vasih podmornica " +
                "(1 - " +
                (dimenzijaTable * dimenzijaTable) +
                "). Ukupno dozvoljen broj promasaja: " +
                brojPromasaja;

            foreach (Socket klijent in tcpKlijenti.Values)
            {
                TcpPoruke.Posalji(klijent, pravila);
            }

            Console.WriteLine(
                "Pravila igre poslata svim igracima.");

            PollingServer pollingServer =
                new PollingServer(tcpKlijenti);

            pollingServer.Pokreni((id, poruka) =>
            {
                Console.WriteLine(
                    "Igrac " + id + ": " + poruka);

                pollingServer.Posalji(
                    id, "Primljeno: " + poruka);
            });

            Console.ReadKey();
        }
    }
}