// アビリティ自身が付けるバフ(TriggeredBuffs)の付き先(D-191)
public enum BuffRecipient
{
    Self,             // 使った本人
    AlliesExceptSelf, // 使った本人以外の、生きている味方全員(例: 回転斬りのかばう)
    AllAllies,        // 使った本人を含む、生きている味方全員(例: 癒しの風の風の恵み)。シリアライズ済みassetの番号を変えないよう末尾に足す
}
