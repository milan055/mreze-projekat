using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace Common
{
    public static class TcpPoruke
    {
        public static void Posalji(
            Socket socket, string poruka)
        {
            byte[] podaci =
                Encoding.UTF8.GetBytes(poruka + "\n");

            int ukupnoPoslato = 0;

            while (ukupnoPoslato < podaci.Length)
            {
                int poslato = socket.Send(
                    podaci,
                    ukupnoPoslato,
                    podaci.Length - ukupnoPoslato,
                    SocketFlags.None);

                if (poslato == 0)
                {
                    throw new IOException(
                        "TCP konekcija je prekinuta.");
                }

                ukupnoPoslato += poslato;
            }
        }

        public static string Primi(Socket socket)
        {
            List<byte> podaci = new List<byte>();

            byte[] buffer = new byte[1];

            while (true)
            {
                int primljeno = socket.Receive(buffer);

                if (primljeno == 0)
                {
                    throw new IOException(
                        "TCP konekcija je prekinuta.");
                }

                if (buffer[0] == (byte)'\n')
                {
                    break;
                }

                podaci.Add(buffer[0]);

                if (podaci.Count > 65536)
                {
                    throw new IOException(
                        "TCP poruka je predugacka.");
                }
            }

            return Encoding.UTF8.GetString(
                podaci.ToArray());
        }
    }
}