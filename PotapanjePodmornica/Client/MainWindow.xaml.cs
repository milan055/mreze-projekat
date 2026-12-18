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
        private bool igraUToku = false;
        private bool cekamOdgovor = false;
        private bool eliminisan = false;
        private bool igraZavrsena = false;

        private int idProtivnika = 0;

        private string stanjeProtivnickeTable = "";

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
                else
                {
                    polje.Click += ProtivnickoPolje_Click;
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
            if (igraZavrsena)
            {
                return;
            }

            if (ObradiZavrsetak(poruka))
            {
                return;
            }

            if (eliminisan)
            {
                return;
            }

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

            if (ObradiPorukuIgre(poruka))
            {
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

            if (igraZavrsena)
            {
                return;
            }

            cekamPotvrdu = false;

            if (!igraUToku && !eliminisan)
            {
                ZakljucajPostavljanje(true);
            }

            igraUToku = false;

            cekamOdgovor = false;

            OsveziKontroleGadjanja();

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

        private void ZapocniIgru(string igraci)
        {
            igraUToku = true;

            cekamOdgovor = false;

            idProtivnika = 0;

            panelPostavljanje.Visibility =
                Visibility.Collapsed;

            panelGadjanje.Visibility =
                Visibility.Visible;

            txtFaza.Text = "Igra u toku";

            txtUputstvo.Text =
                "Izaberite protivnika.";

            txtPogoci.Text = "0";

            txtPromasaji.Text =
                "0 / " + dozvoljeniPromasaji;

            OsveziProtivnike(igraci);
        }

        private void OsveziProtivnike(string igraci)
        {
            cmbProtivnik.Items.Clear();

            string[] delovi = igraci.Split(',');

            foreach (string deo in delovi)
            {
                int id;

                if (int.TryParse(deo, out id) &&
                    id > 0 &&
                    id != idIgraca &&
                    !cmbProtivnik.Items.Contains(id))
                {
                    cmbProtivnik.Items.Add(id);
                }
            }

            if (cmbProtivnik.Items.Contains(idProtivnika))
            {
                cmbProtivnik.SelectedItem = idProtivnika;
            }
            else if (cmbProtivnik.Items.Count > 0)
            {
                cmbProtivnik.SelectedIndex = 0;
            }

            if (!cekamOdgovor &&
                !cmbProtivnik.Items.Contains(idProtivnika))
            {
                idProtivnika = 0;
            }

            OsveziKontroleGadjanja();
        }

        private void OsveziKontroleGadjanja()
        {
            bool mozeIzbor =
                igraUToku &&
                !cekamOdgovor &&
                idProtivnika == 0 &&
                cmbProtivnik.Items.Count > 0;

            cmbProtivnik.IsEnabled = mozeIzbor;

            btnIzaberiProtivnika.IsEnabled =
                mozeIzbor;

            foreach (Button polje
                in protivnickaTabla.Children)
            {
                int indeks = (int)polje.Tag - 1;

                polje.IsEnabled =
                    igraUToku &&
                    !cekamOdgovor &&
                    idProtivnika > 0 &&
                    cmbProtivnik.Items.Contains(
                        idProtivnika) &&
                    indeks < stanjeProtivnickeTable.Length &&
                    stanjeProtivnickeTable[indeks] == '0';
            }
        }

        private async void btnIzaberiProtivnika_Click(
    object sender, RoutedEventArgs e)
        {
            if (!igraUToku ||
                cekamOdgovor ||
                idProtivnika != 0 ||
                cmbProtivnik.SelectedItem == null)
            {
                return;
            }

            idProtivnika =
                (int)cmbProtivnik.SelectedItem;

            stanjeProtivnickeTable = "";

            string poruka =
                MreznePostavke.Izbor + "|" +
                idProtivnika;

            txtUputstvo.Text =
                "Cekanje protivnicke table...";

            await PosaljiZahtev(poruka);
        }

        private async Task PosaljiZahtev(string poruka)
        {
            Socket socket = tcpSocket;

            if (socket == null)
            {
                return;
            }

            cekamOdgovor = true;

            OsveziKontroleGadjanja();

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

        private async void ProtivnickoPolje_Click(
    object sender, RoutedEventArgs e)
        {
            if (!igraUToku ||
                cekamOdgovor ||
                idProtivnika == 0)
            {
                return;
            }

            Button dugme = (Button)sender;

            int polje = (int)dugme.Tag;

            if (polje > stanjeProtivnickeTable.Length ||
                stanjeProtivnickeTable[polje - 1] != '0')
            {
                return;
            }

            string poruka =
                MreznePostavke.Gadjanje + "|" + polje;

            txtUputstvo.Text =
                "Gadjate polje " + polje + "...";

            await PosaljiZahtev(poruka);
        }

        private void PrikaziStanjeTable(
    UniformGrid tabla, string stanje)
        {
            if (stanje.Length !=
                dimenzijaTable * dimenzijaTable)
            {
                throw new InvalidOperationException(
                    "Neispravno stanje table.");
            }

            foreach (char znak in stanje)
            {
                if (znak != '0' &&
                    znak != '#' &&
                    znak != 'X')
                {
                    throw new InvalidOperationException(
                        "Nepoznata oznaka polja.");
                }
            }

            for (int i = 0; i < stanje.Length; i++)
            {
                Button polje =
                    (Button)tabla.Children[i];

                switch (stanje[i])
                {
                    case '0':

                        if (tabla == protivnickaTabla)
                        {
                            polje.Content =
                                (i + 1).ToString();

                            polje.Background =
                                new SolidColorBrush(
                                    Color.FromRgb(25, 48, 73));
                        }

                        break;

                    case '#':

                        polje.Content = "#";

                        polje.Background =
                            new SolidColorBrush(
                                Color.FromRgb(100, 116, 139));

                        break;

                    case 'X':

                        polje.Content = "X";

                        polje.Background =
                            new SolidColorBrush(
                                Color.FromRgb(190, 18, 60));

                        break;
                }
            }
        }

        private void ObradiRezultatGadjanja(
    string[] delovi)
        {
            if (delovi.Length != 6)
            {
                throw new InvalidOperationException(
                    "Neispravan rezultat gadjanja.");
            }

            string rezultat = delovi[0];

            int protivnik = int.Parse(delovi[1]);

            int polje = int.Parse(delovi[2]);

            int pogoci = int.Parse(delovi[3]);

            int promasaji = int.Parse(delovi[4]);

            if (!cekamOdgovor ||
                protivnik != idProtivnika)
            {
                throw new InvalidOperationException(
                    "Neocekivan rezultat gadjanja.");
            }

            stanjeProtivnickeTable = delovi[5];

            PrikaziStanjeTable(
                protivnickaTabla,
                stanjeProtivnickeTable);

            txtPogoci.Text = pogoci.ToString();

            txtPromasaji.Text =
                promasaji + " / " + dozvoljeniPromasaji;

            cekamOdgovor = false;

            if (rezultat == MreznePostavke.Pogodio)
            {
                txtUputstvo.Text =
                    "Pogodili ste polje " + polje +
                    "! Gadjajte ponovo.";
            }
            else if (rezultat ==
                     MreznePostavke.Potopio)
            {
                txtUputstvo.Text =
                    "Potopili ste podmornicu! " +
                    "Gadjajte ponovo.";
            }
            else if (rezultat ==
                     MreznePostavke.Promasio)
            {
                idProtivnika = 0;

                txtUputstvo.Text =
                    "Promasili ste. " +
                    "Ponovo izaberite protivnika.";
            }

            if (!cmbProtivnik.Items.Contains(idProtivnika))
            {
                idProtivnika = 0;
            }

            OsveziKontroleGadjanja();
        }

        private bool ObradiPorukuIgre(string poruka)
        {
            string[] delovi = poruka.Split('|');

            if (delovi[0] == MreznePostavke.Pocetak &&
                delovi.Length == 2 &&
                postavljanjeZakljucano &&
                !cekamPotvrdu &&
                !igraUToku)
            {
                ZapocniIgru(delovi[1]);

                return true;
            }

            if (!igraUToku)
            {
                return false;
            }

            switch (delovi[0])
            {
                case MreznePostavke.Tabla:

                    if (delovi.Length != 3 ||
                        !cekamOdgovor ||
                        int.Parse(delovi[1]) != idProtivnika)
                    {
                        throw new InvalidOperationException(
                            "Neispravan odgovor za tablu.");
                    }

                    stanjeProtivnickeTable = delovi[2];

                    PrikaziStanjeTable(
                        protivnickaTabla,
                        stanjeProtivnickeTable);

                    cekamOdgovor = false;

                    if (!cmbProtivnik.Items.Contains(
                        idProtivnika))
                    {
                        idProtivnika = 0;

                        txtUputstvo.Text =
                            "Izaberite drugog protivnika.";
                    }
                    else
                    {
                        txtUputstvo.Text =
                            "Izabrali ste igraca " +
                            idProtivnika +
                            ". Kliknite na polje za gadjanje.";
                    }

                    OsveziKontroleGadjanja();

                    return true;

                case MreznePostavke.Pogodio:
                case MreznePostavke.Promasio:
                case MreznePostavke.Potopio:

                    ObradiRezultatGadjanja(delovi);

                    return true;

                case MreznePostavke.MojaTabla:

                    if (delovi.Length == 2)
                    {
                        PrikaziStanjeTable(
                            mojaTabla, delovi[1]);
                    }

                    return true;

                case MreznePostavke.Igraci:

                    if (delovi.Length == 2)
                    {
                        OsveziProtivnike(delovi[1]);
                    }

                    return true;

                case MreznePostavke.Greska:

                    if (cekamOdgovor)
                    {
                        cekamOdgovor = false;

                        idProtivnika = 0;

                        OsveziKontroleGadjanja();
                    }

                    txtUputstvo.Text =
                        delovi.Length > 1
                            ? delovi[1]
                            : "Greska servera.";

                    return true;
            }

            return false;
        }

        private void EliminisiIgraca(string razlog)
        {
            eliminisan = true;

            igraUToku = false;

            cekamOdgovor = false;

            idProtivnika = 0;

            OsveziKontroleGadjanja();

            panelGadjanje.Visibility =
                Visibility.Collapsed;

            panelRezultat.Visibility =
                Visibility.Visible;

            txtFaza.Text = "Eliminisan";

            txtRezultatNaslov.Text =
                "ELIMINISANI STE";

            txtRezultatNaslov.Foreground =
                new SolidColorBrush(
                    Color.FromRgb(251, 113, 133));

            if (razlog == "PROMASAJI")
            {
                txtRezultatDetalji.Text =
                    "Dostigli ste dozvoljeni broj promasaja.";
            }
            else if (razlog == "PODMORNICE")
            {
                txtRezultatDetalji.Text =
                    "Sve vase podmornice su potopljene.";
            }
            else
            {
                txtRezultatDetalji.Text =
                    "Vise ne ucestvujete u igri.";
            }

            txtUputstvo.Text =
                "Cekanje zavrsetka igre...";
        }

        private void ZavrsiIgru(string rezultat, int pogoci)
        {
            igraZavrsena = true;

            igraUToku = false;

            cekamOdgovor = false;

            idProtivnika = 0;

            OsveziKontroleGadjanja();

            panelPostavljanje.Visibility =
                Visibility.Collapsed;

            panelGadjanje.Visibility =
                Visibility.Collapsed;

            panelRezultat.Visibility =
                Visibility.Visible;

            txtFaza.Text = "Igra zavrsena";

            txtPogoci.Text = pogoci.ToString();

            if (rezultat == MreznePostavke.Pobednik)
            {
                txtRezultatNaslov.Text = "POBEDA!";

                txtRezultatNaslov.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(74, 222, 128));
            }
            else
            {
                txtRezultatNaslov.Text = "PORAZ";

                txtRezultatNaslov.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(251, 113, 133));
            }

            txtRezultatDetalji.Text =
                "Ukupno pogodaka: " + pogoci;

            txtUputstvo.Text =
                "Igra je zavrsena. " +
                "Rezultat je primljen sa servera.";

            btnPrijava.Content = "IGRA ZAVRSENA";

            txtStatus.Text =
                "TCP konekcija je zatvorena.";

            if (tcpSocket != null)
            {
                Socket socket = tcpSocket;

                tcpSocket = null;

                socket.Close();
            }
        }

        private bool ObradiZavrsetak(string poruka)
        {
            string[] delovi = poruka.Split('|');

            if (delovi[0] == MreznePostavke.Eliminisan)
            {
                if (delovi.Length != 2)
                {
                    throw new InvalidOperationException(
                        "Neispravna poruka eliminacije.");
                }

                EliminisiIgraca(delovi[1]);

                return true;
            }

            if (delovi[0] == MreznePostavke.Rezultat)
            {
                int pogoci;

                if (delovi.Length != 3 ||
                    !int.TryParse(delovi[2], out pogoci) ||
                    pogoci < 0)
                {
                    throw new InvalidOperationException(
                        "Neispravan rezultat igre.");
                }

                if (delovi[1] != MreznePostavke.Pobednik &&
                    delovi[1] != MreznePostavke.Gubitnik)
                {
                    throw new InvalidOperationException(
                        "Nepoznat rezultat igre.");
                }

                ZavrsiIgru(delovi[1], pogoci);

                return true;
            }

            return false;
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