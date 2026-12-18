using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Common;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Windows.Media;

namespace Client
{
    public partial class MainWindow : Window
    {
        private int idIgraca;
        private IPAddress tcpIpAdresa;
        private int tcpPort;

        private Socket tcpSocket;
        private int dimenzijaTable;
        private int dozvoljeniPromasaji;
        private List<int[]> postavljenePodmornice = new List<int[]>();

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

                PrikaziPravila(pravila);

                txtStatus.Text =
                    "UDP prijava i TCP konekcija uspesne.";

                txtIpAdresa.IsEnabled = false;

                btnPrijava.Content = "POVEZAN";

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

        private void PrikaziPravila(string pravila)
        {
            Match rezultat = Regex.Match(
                pravila,
                @"Velicina table je (\d+)x(\d+),.*" +
                @"Ukupno dozvoljen broj promasaja: (\d+)");

            if (!rezultat.Success)
            {
                throw new InvalidOperationException(
                    "Neispravna pravila igre.");
            }

            dimenzijaTable =
                int.Parse(rezultat.Groups[1].Value);

            int drugaDimenzija =
                int.Parse(rezultat.Groups[2].Value);

            dozvoljeniPromasaji =
                int.Parse(rezultat.Groups[3].Value);

            if (dimenzijaTable != drugaDimenzija ||
                dimenzijaTable < 4 ||
                dimenzijaTable > 40 ||
                dozvoljeniPromasaji < 1)
            {
                throw new InvalidOperationException(
                    "Neispravna dimenzija ili limit igre.");
            }

            txtIgrac.Text = idIgraca.ToString();

            txtDimenzija.Text =
                dimenzijaTable + " x " + dimenzijaTable;

            txtLimit.Text =
                dozvoljeniPromasaji.ToString();

            txtFaza.Text = "Povezan";

            txtFaza.Text = "Postavljanje podmornica";

            txtUputstvo.Text =
                "Izaberite orijentaciju i kliknite na svoju tablu.";

            postavljenePodmornice.Clear();

            KreirajTablu(mojaTabla);
            KreirajTablu(protivnickaTabla);

            cmbOrijentacija.IsEnabled = true;

            OsveziPostavljanje();
        }

        private void KreirajTablu(UniformGrid tabla)
        {
            tabla.Children.Clear();

            tabla.Rows = dimenzijaTable;
            tabla.Columns = dimenzijaTable;

            for (int i = 1;
                i <= dimenzijaTable * dimenzijaTable;
                i++)
            {
                Button polje = new Button();

                polje.Content = i.ToString();

                polje.Tag = i;

                polje.Style =
                    (Style)FindResource("PoljeTable");

                polje.IsEnabled = tabla == mojaTabla;

                if (tabla == mojaTabla)
                {
                    polje.Click += MojePolje_Click;
                }

                tabla.Children.Add(polje);
            }
        }

        private void MojePolje_Click(object sender, RoutedEventArgs e)
        {
            if (postavljenePodmornice.Count >=
                dimenzijaTable)
            {
                txtUputstvo.Text =
                    "Sve podmornice su postavljene.";

                return;
            }

            Button dugme = (Button)sender;

            int polje = (int)dugme.Tag;

            int red = (polje - 1) / dimenzijaTable;

            int kolona = (polje - 1) % dimenzijaTable;

            int orijentacija = cmbOrijentacija.SelectedIndex;

            int drugiRed = red;

            int drugaKolona = kolona;

            switch (orijentacija)
            {
                case 0:
                    drugiRed++;
                    drugaKolona++;
                    break;

                case 1:
                    drugiRed++;
                    drugaKolona--;
                    break;

                case 2:
                    drugiRed--;
                    drugaKolona++;
                    break;

                case 3:
                    drugiRed--;
                    drugaKolona--;
                    break;
            }

            if (drugiRed < 0 ||
                drugiRed >= dimenzijaTable ||
                drugaKolona < 0 ||
                drugaKolona >= dimenzijaTable)
            {
                txtUputstvo.Text =
                    "Podmornica izlazi van table.";

                return;
            }

            int drugoPolje =
                drugiRed * dimenzijaTable + kolona + 1;

            int trecePolje =
                red * dimenzijaTable + drugaKolona + 1;

            int[] novaPodmornica =
            {
                polje,
                drugoPolje,
                trecePolje
            };

            if (!MozePostavljanje(novaPodmornica))
            {
                txtUputstvo.Text =
                    "Podmornice ne smeju da se dodiruju.";

                return;
            }

            postavljenePodmornice.Add(novaPodmornica);

            OsveziPostavljanje();

            if (postavljenePodmornice.Count ==
                dimenzijaTable)
            {
                txtUputstvo.Text =
                    "Uspesno ste postavili sve podmornice!";
            }
            else
            {
                txtUputstvo.Text =
                    "Podmornica je postavljena.";
            }
        }

        private bool MozePostavljanje(int[] novaPodmornica)
        {
            foreach (int novoPolje in novaPodmornica)
            {
                int noviRed =
                    (novoPolje - 1) / dimenzijaTable;

                int novaKolona =
                    (novoPolje - 1) % dimenzijaTable;

                foreach (int[] podmornica
                    in postavljenePodmornice)
                {
                    foreach (int staroPolje in podmornica)
                    {
                        int stariRed =
                            (staroPolje - 1) / dimenzijaTable;

                        int staraKolona =
                            (staroPolje - 1) % dimenzijaTable;

                        if (Math.Abs(noviRed - stariRed) <= 1 &&
                            Math.Abs(novaKolona - staraKolona) <= 1)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private void OsveziPostavljanje()
        {
            Brush bojaPolja =
                new SolidColorBrush(
                    Color.FromRgb(25, 48, 73));

            Brush bojaPodmornice =
                new SolidColorBrush(
                    Color.FromRgb(8, 145, 178));

            foreach (Button polje in mojaTabla.Children)
            {
                polje.Background = bojaPolja;
            }

            foreach (int[] podmornica
                in postavljenePodmornice)
            {
                foreach (int brojPolja in podmornica)
                {
                    Button polje = (Button)
                        mojaTabla.Children[brojPolja - 1];

                    polje.Background = bojaPodmornice;
                }
            }

            txtBrojPodmornica.Text =
                "Podmornice: " +
                postavljenePodmornice.Count +
                " / " + dimenzijaTable;

            btnPonisti.IsEnabled =
                postavljenePodmornice.Count > 0;

            btnOcisti.IsEnabled =
                postavljenePodmornice.Count > 0;
        }

        private void btnPonisti_Click(
    object sender, RoutedEventArgs e)
        {
            if (postavljenePodmornice.Count > 0)
            {
                int indeks =
                    postavljenePodmornice.Count - 1;

                postavljenePodmornice.RemoveAt(indeks);

                OsveziPostavljanje();

                txtUputstvo.Text =
                    "Poslednja podmornica je uklonjena.";
            }
        }

        private void btnOcisti_Click(
            object sender, RoutedEventArgs e)
        {
            postavljenePodmornice.Clear();

            OsveziPostavljanje();

            txtUputstvo.Text =
                "Sve podmornice su uklonjene.";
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