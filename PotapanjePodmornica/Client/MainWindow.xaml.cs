using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Common;

namespace Client
{
    public partial class MainWindow : Window
    {
        private int idIgraca;
        private IPAddress tcpIpAdresa;
        private int tcpPort;

        private Socket tcpSocket;

        public MainWindow()
        {
            InitializeComponent();
        }

        private async void btnPrijava_Click(
            object sender, RoutedEventArgs e)
        {
            IPAddress ipAdresa;

            if (!IPAddress.TryParse(
                txtIpAdresa.Text, out ipAdresa) ||
                ipAdresa.AddressFamily !=
                AddressFamily.InterNetwork)
            {
                txtStatus.Text = "Neispravna IP adresa.";
                return;
            }

            btnPrijava.IsEnabled = false;

            txtStatus.Text =
                "Cekanje da se svi igraci prijave...";

            try
            {
                string odgovor = await Task.Run(
                    () => PrijaviSe(ipAdresa));

                string[] delovi = odgovor.Split('|');

                if (delovi.Length != 4 ||
                    delovi[0] != MreznePostavke.Konekcija)
                {
                    txtStatus.Text =
                        "Neispravan odgovor servera.";

                    btnPrijava.IsEnabled = true;
                    return;
                }

                tcpIpAdresa = IPAddress.Parse(delovi[1]);
                tcpPort = int.Parse(delovi[2]);
                idIgraca = int.Parse(delovi[3]);

                txtStatus.Text =
                    "UDP prijava uspesna!\n" +
                    "ID igraca: " + idIgraca + "\n" +
                    "TCP povezivanje...";

                tcpSocket = new Socket(
                    AddressFamily.InterNetwork,
                    SocketType.Stream,
                    ProtocolType.Tcp);

                string pravila = await Task.Run(
                    () => PoveziSeTcp());

                txtStatus.Text =
                    "TCP konekcija uspesna!\n" +
                    "ID igraca: " + idIgraca +
                    "\n\n" + pravila;

                btnTest.IsEnabled = true;
            }
            catch (Exception ex)
            {
                if (tcpSocket != null)
                {
                    tcpSocket.Close();
                    tcpSocket = null;
                }

                txtStatus.Text = "Greska: " + ex.Message;
                btnPrijava.IsEnabled = true;
            }
        }

        private string PrijaviSe(IPAddress ipAdresa)
        {
            using (Socket udpSocket = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Dgram,
                ProtocolType.Udp))
            {
                udpSocket.ReceiveTimeout = 180000;

                IPEndPoint serverEP = new IPEndPoint(
                    ipAdresa,
                    MreznePostavke.UdpPort);

                byte[] podaci = Encoding.UTF8.GetBytes(
                    MreznePostavke.Prijava);

                udpSocket.SendTo(podaci, serverEP);

                byte[] buffer = new byte[1024];

                EndPoint odgovorEP = new IPEndPoint(
                    IPAddress.Any, 0);

                int primljeno = udpSocket.ReceiveFrom(
                    buffer, ref odgovorEP);

                if (!serverEP.Equals(odgovorEP))
                {
                    return "";
                }

                return Encoding.UTF8.GetString(
                    buffer, 0, primljeno);
            }
        }

        private string PoveziSeTcp()
        {
            IPEndPoint serverEP = new IPEndPoint(
                tcpIpAdresa, tcpPort);

            tcpSocket.Connect(serverEP);

            string poruka =
                MreznePostavke.Identifikacija +
                "|" + idIgraca;

            TcpPoruke.Posalji(tcpSocket, poruka);

            string pravila =
                TcpPoruke.Primi(tcpSocket);

            return pravila;
        }

        private async void btnTest_Click(object sender, RoutedEventArgs e)
        {
            string poruka = txtTestPoruka.Text;

            if (string.IsNullOrWhiteSpace(poruka))
            {
                txtTestOdgovor.Text =
                    "Unesite test poruku.";

                return;
            }

            btnTest.IsEnabled = false;

            try
            {
                string odgovor = await Task.Run(() =>
                {
                    TcpPoruke.Posalji(
                        tcpSocket, poruka);

                    return TcpPoruke.Primi(tcpSocket);
                });

                txtTestOdgovor.Text = odgovor;

                btnTest.IsEnabled = true;
            }
            catch (Exception ex)
            {
                txtTestOdgovor.Text =
                    "Greska: " + ex.Message;

                tcpSocket.Close();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            if (tcpSocket != null)
            {
                tcpSocket.Close();
            }

            base.OnClosed(e);
        }
    }
}