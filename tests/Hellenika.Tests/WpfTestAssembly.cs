using Xunit;

// WPF's application resource packages are process-wide. The edition and reader
// tests each create STA dispatchers, but concurrent XAML loads can race inside
// PackagePart.CleanUpRequestedStreamsList. Keep all assertions enabled and
// serialize test collections; this does not change application threading.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
