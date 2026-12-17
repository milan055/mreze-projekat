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

            Console.WriteLine("=== POTAPANJE PODMORNICA ===");

            Console.Write("Unesite broj igraca: ");

            while (!int.TryParse(Console.ReadLine(),
                out brojIgraca) || brojIgraca < 2)
            {
                Console.Write("Unesite najmanje 2 igraca: ");
            }

            IPAddress ipAdresa = IPAddress.Loopback;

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
            Console.ReadKey();
        }
    }
}