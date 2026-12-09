public static class NavalSessionSettings
{
    public const float SailSpawnDistance=250f,SteamSpawnDistance=1200f;
    public static float EnemySpawnDistance {get{return Era==NavalEra.Steam?SteamSpawnDistance:SailSpawnDistance;}}
    public static bool BismarckTrial {get;private set;}
    private static NavalShipDefinition previousTrialPlayer,previousTrialEnemy;
    public static NavalEra Era {get;private set;}
    public static NavalShipDefinition PlayerShip=NavalShipDefinition.Brigantine;
    public static NavalShipDefinition EnemyShip=NavalShipDefinition.Brigantine;
    public static NavalShipDefinition[] Choices {get{return Era==NavalEra.Steam?NavalShipDefinition.SteamChoices:NavalShipDefinition.Choices;}}
    public static void Configure(NavalEra era,bool bismarckTrial=false)
    {
        if(bismarckTrial&&!BismarckTrial){previousTrialPlayer=PlayerShip;previousTrialEnemy=EnemyShip;}
        if(!bismarckTrial&&BismarckTrial){PlayerShip=previousTrialPlayer;EnemyShip=previousTrialEnemy;}
        BismarckTrial=bismarckTrial;
        if(BismarckTrial){Era=era;PlayerShip=NavalShipDefinition.Battleship;EnemyShip=NavalShipDefinition.Novik;return;}
        Era=era;
        if(era==NavalEra.Steam){if(!PlayerShip.SteamPowered)PlayerShip=NavalShipDefinition.Ironclad;if(!EnemyShip.SteamPowered)EnemyShip=NavalShipDefinition.Ironclad;}
        else
        {
            if(PlayerShip.SteamPowered)PlayerShip=NavalShipDefinition.Brigantine;
            if(EnemyShip.SteamPowered)EnemyShip=NavalShipDefinition.Brigantine;
        }
    }
}
