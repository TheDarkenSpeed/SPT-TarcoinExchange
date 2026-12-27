using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
namespace TarcoinExchange;

public static class Wallet {
 public static int Count(Item i)=>checked((int)(i.Upd?.StackObjectsCount??1));
 public static bool Under(Item item, MongoId? root, List<Item> items, Dictionary<string,string?>? moves=null){
  if(root==null)return false;
  if(moves==null && item.ParentId==root.Value.ToString())return true;
  string? next=item.Id.ToString();
  for(int depth=0;depth<=items.Count && next!=null;depth++){
   if(next==root.Value.ToString())return true;
   if(moves!=null && moves.TryGetValue(next,out var dest))next=dest;
   else if(depth==0)next=item.ParentId;
   else next=items.FirstOrDefault(i=>i.Id.ToString()==next)?.ParentId;
  }
  return false;
 }
 public static List<Item> In(BotBaseInventory? inv,MongoId? root){
  if(inv?.Items is not {} items||root==null)return [];
  return items.Where(i=>i.Template==Market.Coin && Under(i,root,items)).ToList();
 }
 public static int Balance(BotBaseInventory? inv)=>In(inv,inv?.Stash).Sum(Count);
 public static bool Spend(BotBaseInventory? inv,int cost){
  var coins=In(inv,inv?.Stash);
  if(cost<=0||coins.Any(x=>Count(x)<=0)||coins.Sum(Count)<cost)return false;
  foreach(var coin in coins.OrderBy(Count)){
   int n=Count(coin);
   if(n<=cost)inv!.Items!.Remove(coin);
   else coin.Upd!.StackObjectsCount=n-cost;
   cost-=Math.Min(cost,n);
   if(cost==0)break;
  }
  return true;
 }
 public static bool Deny(BotBaseInventory? inv,object body){
  if(inv?.Items is not {} items||inv.Equipment==null)return false;
  var coins=items.Where(x=>x.Template==Market.Coin).ToList();
  if(coins.Count==0)return false;
  Dictionary<string,string?> changes=new();
  void Move(MongoId? id,string? parent){if(id.HasValue) changes[id.Value.ToString()]=parent;}
  switch(body){
   case InventoryMoveRequestData m:Move(m.Item,m.To?.Id);break;
   case InventorySwapRequestData s:Move(s.Item,s.To?.Id);Move(s.Item2,s.To2?.Id);break;
   case InventorySplitRequestData b:
    if(coins.FirstOrDefault(i=>i.Id==b.SplitItem) is {} src && (b.Count is null or <=0 || b.Count>=Count(src)))return true;
    Move(b.SplitItem,b.Container?.Id);break;
   case InventorySortRequestData sort:foreach(var i in sort.ChangedItems??[])Move(i.Id,i.ParentId);break;
   case InventoryTransferRequestData t:
    return coins.Any(i=>i.Id==t.Item && (t.Count is null or <=0||t.Count>Count(i)))||
      coins.Any(i=>i.Id==t.With && Under(i,inv.Equipment,items));
   case InventoryMergeRequestData g:return coins.Any(i=>i.Id==g.With&&Under(i,inv.Equipment,items));
   default:return false;
  }
  return coins.Any(i=>Under(i,inv.Equipment,items,changes)&&(!Under(i,inv.Equipment,items)||changes.ContainsKey(i.Id.ToString())));
 }
}
