public class LambdaLookup
{
    public void Update()
    {
        System.Action viaLambda = () => GetComponent<Renderer>();
        void ViaLocalFunction()
        {
            GameObject.Find("Target");
        }
        viaLambda();
        ViaLocalFunction();
    }
}
