public static class NavalSessionPolicy
{
    public static bool Runs(bool spectating,bool playerPresent,bool playerAlive,bool inputEnabled,bool paused,bool sameScene,
        bool photoMode=false,bool advancePhoto=false)
    {return !paused&&sameScene&&(photoMode?advancePhoto:spectating||playerPresent&&playerAlive&&inputEnabled);}
}
