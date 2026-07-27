public class LateUpdateLookup
{
    public void LateUpdate()
    {
        var renderer = GetComponent<Renderer>(); // expect: P001 warning
    }
}
