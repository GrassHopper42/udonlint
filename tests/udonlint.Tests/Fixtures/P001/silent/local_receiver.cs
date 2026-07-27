public class LookupHelper
{
    public void Find() { }
}

public class LocalReceiver
{
    public void Update()
    {
        LookupHelper h = new LookupHelper();
        h.Find();
    }
}

public class ParameterReceiver
{
    public void Update(LookupHelper h)
    {
        h.Find();
    }
}
