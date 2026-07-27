public class TryDirective
{
    public void Update()
    {
        // udonlint: disable-next-line P001 -- try 헤더에는 억제할 식이 없음 // expect: M002 warning
        try { GetComponent<object>(); } // expect: P001 warning
        catch { }
    }
}
