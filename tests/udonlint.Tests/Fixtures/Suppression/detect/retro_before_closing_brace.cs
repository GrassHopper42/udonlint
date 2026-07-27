public class RetroBeforeClosingBrace
{
    public void Update()
    {
        if (GetComponent<object>() != null) // expect: P001 warning
        {
            // udonlint: disable-next-line P001 -- 소급 시도
        } // expect: M002 warning
    }
}
