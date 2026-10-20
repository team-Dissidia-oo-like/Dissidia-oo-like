// アビリティ自身が付けるバフ(TriggeredBuffs)の付き先(D-191)
public enum BuffRecipient
{
    Self,             // 使った本人
    AlliesExceptSelf, // 使った本人以外の、生きている味方全員(例: 回転斬りのかばう)
}
