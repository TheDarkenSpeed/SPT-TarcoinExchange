using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
namespace TarcoinExchange;

// Access serialized by Runtime.mutex. Only keep IDs so later changes win.
public sealed class Sync {
 readonly Dictionary<MongoId,HashSet<MongoId>> pending=new();
 public bool Pay(MongoId id,BotBaseInventory? inv,int cost){
  var before=Wallet.In(inv,inv?.Stash).ToDictionary(i=>i.Id,Wallet.Count);
  if(!Wallet.Spend(inv,cost))return false;
  foreach(var i in inv!.Items!)
   if(before.TryGetValue(i.Id,out int old)&&Wallet.Count(i)==old)before.Remove(i.Id);
  if(!pending.TryGetValue(id,out var set))pending[id]=set=[];
  set.UnionWith(before.Keys);
  Console.WriteLine($"[TC 2.1.1] Queued {set.Count} stack(s)");
  return true;
 }
 public void Clear(MongoId id)=>pending.Remove(id);
 public bool Stale(MongoId id,object body){
  if(!pending.TryGetValue(id,out var set))return false;
  bool Hit(MongoId? x)=>x.HasValue&&set.Contains(x.Value);
  return body switch{
   InventorySplitRequestData a=>Hit(a.SplitItem),
   InventoryMergeRequestData a=>Hit(a.Item)||Hit(a.With),
   InventoryTransferRequestData a=>Hit(a.Item)||Hit(a.With),
   InventoryMoveRequestData a=>Hit(a.Item),
   InventorySwapRequestData a=>Hit(a.Item)||Hit(a.Item2),
   InventoryRemoveRequestData a=>Hit(a.Item),
   InventorySortRequestData a=>a.ChangedItems?.Any(i=>Hit(i.Id))==true,
   _=>false
  };
 }
 public void Flush(MongoId id,BotBaseInventory? inv,ItemEventRouterResponse output){
  if(!pending.TryGetValue(id,out var set)||inv?.Items==null||
    output.ProfileChanges?.GetValueOrDefault(id)?.Items is not {} delta)return;
  delta.ChangedItems??=[];delta.DeletedItems??=[];
  int changed=0,deleted=0;
  foreach(var key in set){
   var current=inv.Items.FirstOrDefault(i=>i.Id==key);
   delta.ChangedItems.RemoveAll(i=>i.Id==key);
   delta.DeletedItems.RemoveAll(i=>i.Id==key);
   if(current==null){
    delta.NewItems?.RemoveAll(i=>i.Id==key);
    delta.DeletedItems.Add(new DeletedItem{Id=key});deleted++;
   }else if(current.Template==Market.Coin){
    if(delta.NewItems?.FindIndex(i=>i.Id==key) is >=0 and int index)delta.NewItems[index]=current;
    else delta.ChangedItems.Add(current);
    changed++;
   }
  }
  bool retry=output.Warnings?.Count>0;
  if(!retry)Clear(id);
  Console.WriteLine($"[TC 2.1.1] Inventory change={changed} del={deleted} retry={retry}");
 }
}
