public class CachedLookup
{
    private object cached;
    public void Start() { cached = GetComponent<object>(); }
    public void Update() { Use(cached); }
    private void Use(object value) { }
}
