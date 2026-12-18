using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Shaders;

namespace Vj_S0le_0;

public partial class ShaderBrowserWindow : Window
{
    private sealed class Card : INotifyPropertyChanged
    {
        public ShaderModule.ShaderEntry Entry { get; }
        public string Name => ShaderThumbnailLabels.Title(Entry.FileName);
        public string File => Entry.FileName;
        public ImageSource? Thumbnail { get; private set; }
        public string Status { get; private set; }
        public bool Ready => Thumbnail != null;
        public event PropertyChangedEventHandler? PropertyChanged;

        public Card(ShaderModule.ShaderEntry entry)
        {
            Entry = entry;
            Status = entry.ParseError == null ? "Gerando prévia…" : "Erro de leitura";
        }

        public void Complete(byte[]? pixels, int width, int height, string? error)
        {
            if (pixels != null)
            {
                var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
                image.Freeze();
                Thumbnail = image;
                Status = "";
            }
            else Status = error ?? "Prévia indisponível";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumbnail)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
        }
    }

    private readonly List<Card> _cards;
    private readonly Queue<Card> _pending = new();
    private readonly ICollectionView _view;
    private Card? _inFlight;
    private bool _started;
    public event Action<ShaderModule.ShaderEntry?>? PreviewRequested;
    public event Action<string>? Applied;

    internal ShaderBrowserWindow(IEnumerable<ShaderModule.ShaderEntry> entries, string? initial, string target)
    {
        InitializeComponent();
        TargetText.Text = target + " · Imagens estáticas com cartão de teste e sinais de áudio simulados.";
        _cards = entries.Select(e => new Card(e)).ToList();
        _view = CollectionViewSource.GetDefaultView(_cards);
        _view.Filter = item =>
        {
            var query = SearchBox.Text.Trim();
            return item is Card card && (query.Length == 0 ||
                card.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                card.File.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                card.Entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
        };
        ShaderList.ItemsSource = _view;
        ShaderList.SelectedItem = _cards.FirstOrDefault(c => c.File.Equals(initial, StringComparison.OrdinalIgnoreCase))
            ?? _cards.FirstOrDefault();
        Loaded += (_, _) =>
        {
            _started = true;
            var selected = ShaderList.SelectedItem as Card;
            if (selected != null && selected.Entry.ParseError == null) _pending.Enqueue(selected);
            foreach (var card in _cards)
                if (card != selected && card.Entry.ParseError == null) _pending.Enqueue(card);
            Next();
        };
        Closed += (_, _) => { _started = false; PreviewRequested?.Invoke(null); };
        UpdateSelection();
    }

    private void Next()
    {
        if (!_started || _inFlight != null) return;
        _inFlight = _pending.Count > 0 ? _pending.Dequeue() : null;
        PreviewRequested?.Invoke(_inFlight?.Entry);
    }

    internal void Receive(ShaderModule.ShaderEntry entry, byte[]? pixels, int width, int height, string? error)
    {
        if (_inFlight?.Entry != entry) return;
        _inFlight.Complete(pixels, width, height, error);
        _inFlight = null;
        UpdateSelection();
        Next();
    }

    private void SearchChanged(object sender, TextChangedEventArgs e) => _view?.Refresh();
    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelection();
    private void UpdateSelection()
    {
        if (ApplyButton == null || SelectionText == null) return;
        var card = ShaderList.SelectedItem as Card;
        ApplyButton.IsEnabled = card?.Ready == true;
        SelectionText.Text = card == null ? "Nenhum shader selecionado." :
            card.Ready ? card.File : card.File + " · " + (card.Entry.ParseError ?? card.Status);
    }
    private void CloseClick(object sender, RoutedEventArgs e) => Close();
    private void ApplyClick(object sender, RoutedEventArgs e)
    {
        if (ShaderList.SelectedItem is not Card { Ready: true } card) return;
        Applied?.Invoke(card.File);
        Close();
    }
}
