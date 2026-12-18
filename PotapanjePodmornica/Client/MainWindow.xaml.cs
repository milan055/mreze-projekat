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
        private bool postavljanjeZakljucano = false;
        private bool cekamPotvrdu = false;
        private bool zatvorenProzor = false;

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

                _ = PrijemPoruka(tcpSocket);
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

            btnPonisti.IsEnabled = !postavljanjeZakljucano && postavljenePodmornice.Count > 0;

            btnOcisti.IsEnabled =
                !postavljanjeZakljucano &&
                postavljenePodmornice.Count > 0;

            btnPotvrdi.IsEnabled =
                !postavljanjeZakljucano &&
                postavljenePodmornice.Count ==
                dimenzijaTable;
        }

        private void ZakljucajPostavljanje(bool zakljucano)
        {
            postavljanjeZakljucano = zakljucano;

            cmbOrijentacija.IsEnabled = !zakljucano;

            foreach (Button polje in mojaTabla.Children)
            {
                polje.IsEnabled = !zakljucano;
            }

            OsveziPostavljanje();
        }

        private async void btnPotvrdi_Click(
    object sender, RoutedEventArgs e)
        {
            if (postavljanjeZakljucano ||
                tcpSocket == null ||
                postavljenePodmornice.Count !=
                dimenzijaTable)
            {
                return;
            }

            List<int> pozicije = new List<int>();

            foreach (int[] podmornica
                in postavljenePodmornice)
            {
                pozicije.AddRange(podmornica);
            }

            int[] polja = pozicije.ToArray();

            string poruka =
                MreznePostavke.Podmornice + "|" +
                string.Join(",", polja);

            cekamPotvrdu = true;

            ZakljucajPostavljanje(true);

            txtFaza.Text = "Cekanje potvrde servera";

            txtUputstvo.Text =
                "Podmornice se salju serveru...";

            Socket socket = tcpSocket;

            try
            {
                await Task.Run(() =>
                {
                    TcpPoruke.Posalji(socket, poruka);
                });
            }
            catch (Exception ex)
            {
                PrikaziPrekid(socket, ex.Message);
            }
        }

        private async Task PrijemPoruka(Socket socket)
        {
            try
            {
                while (!zatvorenProzor &&
                       tcpSocket == socket)
                {
                    string poruka = await Task.Run(
                        () => TcpPoruke.Primi(socket));

                    if (zatvorenProzor ||
                        tcpSocket != socket)
                    {
                        return;
                    }

                    ObradiPorukuServera(poruka);
                }
            }
            catch (Exception ex)
            {
                PrikaziPrekid(socket, ex.Message);
            }
        }

        private void ObradiPorukuServera(string poruka)
        {
            if (cekamPotvrdu &&
                poruka == MreznePostavke.Spreman)
            {
                cekamPotvrdu = false;

                txtFaza.Text = "Spreman za igru";

                txtUputstvo.Text =
                    "Server je prihvatio podmornice. " +
                    "Cekanje ostalih igraca...";

                return;
            }

            if (cekamPotvrdu &&
                poruka.StartsWith(
                    MreznePostavke.Greska + "|"))
            {
                cekamPotvrdu = false;

                ZakljucajPostavljanje(false);

                txtFaza.Text = "Postavljanje podmornica";

                txtUputstvo.Text =
                    poruka.Substring(
                        MreznePostavke.Greska.Length + 1);

                return;
            }

            if (cekamPotvrdu &&
                poruka.StartsWith(
                    "Primljeno: " +
                    MreznePostavke.Podmornice + "|"))
            {
                txtUputstvo.Text =
                    "Server je primio pozicije. " +
                    "Cekanje validacije podmornica.";

                return;
            }

            txtUputstvo.Text = poruka;
        }
        private void PrikaziPrekid(Socket socket, string greska)
        {
            if (zatvorenProzor ||
                tcpSocket != socket)
            {
                return;
            }

            tcpSocket = null;

            socket.Close();

            cekamPotvrdu = false;

            ZakljucajPostavljanje(true);

            btnPrijava.Content = "PREKINUTA VEZA";

            txtFaza.Text = "Diskonektovan";

            txtStatus.Text = "Greska: " + greska;

            txtUputstvo.Text =
                "Konekcija sa serverom je prekinuta. " +
                "Pokrenite novu igru.";
        }

        private void btnPonisti_Click(object sender, RoutedEventArgs e)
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

        private void btnOcisti_Click(object sender, RoutedEventArgs e)
        {
            postavljenePodmornice.Clear();

            OsveziPostavljanje();

            txtUputstvo.Text =
                "Sve podmornice su uklonjene.";
        }

        protected override void OnClosed(EventArgs e)
        {
            zatvorenProzor = true;

            if (tcpSocket != null)
            {
                tcpSocket.Close();
                tcpSocket = null;
            }

            base.OnClosed(e);
        }
    }
}