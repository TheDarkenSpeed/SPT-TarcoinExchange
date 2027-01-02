using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Helpers.Commerce;
using SPTarkov.Server.Core.Controllers;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.DI.Routing;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Eft.Ws;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Utils;
namespace TarcoinExchange;
[Injectable(InjectionType.Singleton,OnLoadOrder.TraderCallbacks)]
public class Runtime(ProfileHelper profiles,InventoryHelper inventory,NotificationSendHelper notifications,HttpResponseUtil http):IOnLoad {
 static Runtime instance=null!;
 static readonly Sync sync=new();
 static readonly object mutex=new();
 static void ObserveLanguage(string __0,MongoId __2)=>Language.Observe(__0,__2);
 PmcData? P(MongoId id)=>profiles.GetPmcProfile(id);
 public Task OnLoadAsync(CancellationToken token){
  instance=this;
  Install();
  Console.WriteLine("[TC 3.0.0] Physical balance and raid checks active");
  return Task.CompletedTask;
 }
 public static void Install(){
  var h=new Harmony("local.dima.tarcoinexchange.physical");
  void Hook(Type type,string name,string pre,string? post=null){
   var original=AccessTools.Method(type,name)??throw new MissingMethodException(name);
   h.Patch(original,new HarmonyMethod(typeof(Runtime),pre),post==null?null:new HarmonyMethod(typeof(Runtime),post));
  }
  try{
   h.Patch(AccessTools.Method(typeof(SPTarkov.Server.Core.Routers.EventOutputHolder),"UpdateOutputProperties"),postfix:new HarmonyMethod(typeof(Runtime),nameof(Publish)));
   h.Patch(AccessTools.Method(typeof(SPTarkov.Server.Core.Controllers.ProfileController),"GetCompleteProfile"),postfix:new HarmonyMethod(typeof(Runtime),nameof(Reloaded)));
   foreach(var name in new[]{"GetLocalesGlobal","GetLocalesMenu"}){
    var target=AccessTools.Method(typeof(DataCallbacks),name);
    if(target!=null)h.Patch(target,postfix:new HarmonyMethod(typeof(Runtime),nameof(ObserveLanguage)));
   }
   Hook(typeof(TradeController),"BuyTraderItemFromRagfair",nameof(Flea));
   Hook(typeof(TradeHelper),"BuyItem",nameof(Buy));
   var store=typeof(TarcoinStoreService);
   Hook(store,"GetBalance",nameof(Read));
   Hook(store,"TrySpend",nameof(Pay));
   Hook(store,"CreditAsync",nameof(Credit));
   Hook(store,"DepositCarriedTarcoinsAsync",nameof(Extract));
   Hook(typeof(ProfileHelper),"GetCompleteProfile",nameof(Prepare),nameof(Display));
   Hook(typeof(ItemEventRouter),"HandleItemEvent",nameof(Check),nameof(After));
   Hook(typeof(MatchCallbacks),"StartLocalRaidAsync",nameof(Start));
  }catch{h.UnpatchSelf();throw;}
 }
 static void Reloaded(MongoId __0,List<PmcData> __result){
  lock(mutex)if(__result.Count>0 && __result[0].TarCoinBalance==Wallet.Balance(instance.P(__0)?.Inventory))sync.Clear(__0);
 }
 static void Publish(SPTarkov.Server.Core.Routers.EventOutputHolder __instance,MongoId __0){
  lock(mutex)sync.Flush(__0,instance.P(__0)?.Inventory,__instance.GetOutput(__0));
 }
 static bool Invalid(MongoId id,ItemEventRouterResponse output){
  instance.Reject(output,Language.Russian(id)?
   "Покупка TC отменена. Проверь сумму, обнови цену у Механика и попробуй меньшее количество.":
   "TarCoin purchase cancelled. Check your funds, refresh Mechanic’s prices and try a smaller quantity.");
  return false;
 }
 // Reject before the flea controller can decrement the listing.
 static bool Flea(MongoId __0,PmcData __1,RagfairOffer __2,OfferRequest __3,ItemEventRouterResponse __4)=>
  TradeGuard.Valid(__2.Root,__3.Count,__3.Items,__1.Inventory,Market.Current)||Invalid(__0,__4);
 static bool Buy(PmcData __0,ProcessBuyTradeRequestData __1,MongoId __2,ItemEventRouterResponse __4)=>
  TradeGuard.Valid(__1.ItemId,__1.Count,__1.SchemeItems,__0.Inventory,Market.Current)||Invalid(__2,__4);
 static bool Read(MongoId __0,ref int __result){
  lock(mutex)__result=Wallet.Balance(instance.P(__0)?.Inventory);
  return false;
 }
 static bool Pay(MongoId __0,int __1,ref bool __result){
  lock(mutex)__result=sync.Pay(__0,instance.P(__0)?.Inventory,__1);
  return false;
 }
 // The saved digital field is only the unplaced remainder, never a second copy.
 static bool Credit(MongoId __0,int __1,ref Task __result){
  lock(mutex){
   var p=instance.P(__0);
   if(p!=null&&__1>0){p.TarCoinBalance=checked((p.TarCoinBalance??0)+__1);instance.Place(p);}
   __result=instance.Notify(__0,Wallet.Balance(p?.Inventory));
  }
  return false;
 }
 public static int Collect(PmcData pmc,PmcData carrier){
  var inv=carrier.Inventory;
  var coins=Wallet.In(inv,inv?.Equipment);
  int n=coins.Sum(Wallet.Count);
  if(n<=0)return 0;
  int total=checked((pmc.TarCoinBalance??0)+n);
  var ids=coins.Select(i=>i.Id).ToHashSet();
  inv!.Items!.RemoveAll(i=>ids.Contains(i.Id));
  carrier.InsuredItems?.RemoveAll(i=>i.ItemId.HasValue&&ids.Contains(i.ItemId.Value));
  pmc.TarCoinBalance=total;
  return n;
 }
 static bool Extract(MongoId __0,PmcData __1,ref Task<int> __result){
  lock(mutex){
   var p=instance.P(__0);
   var n=p==null?0:Collect(p,__1);
   if(n>0)instance.Place(p!);
   __result=Task.FromResult(n);
  }
  return false;
 }
 void Place(PmcData p){
  if(p.Inventory?.Items is not {} items||p.Inventory.Stash is not {} stash||!(p.TarCoinBalance>0))return;
  var grid=inventory.GetStashSlotMap(p);
  if(grid==null)return;
  while(p.TarCoinBalance>0){
   int n=Math.Min(p.TarCoinBalance.Value,100000);
   var coin=new Item{Id=new MongoId(),Template=Market.Coin,Upd=new Upd{StackObjectsCount=n}};
   var slot=inventory.PlaceItemInContainer(grid,[coin],stash.ToString());
   if(slot.Success!=true||coin.ParentId!=stash.ToString()||coin.Location==null)break;
   items.Add(coin);
   p.TarCoinBalance-=n;
  }
 }
 static void Prepare(MongoId __0){
  lock(mutex){if(instance.P(__0) is {} p)instance.Place(p);}
 }
 static void Display(List<PmcData> __result){
  if(__result.FirstOrDefault() is {} clone)clone.TarCoinBalance=Wallet.Balance(clone.Inventory);
 }
 static bool Start(MongoId __2,ref ValueTask<string> __result){
  var inv=instance.P(__2)?.Inventory;
  if(Wallet.In(inv,inv?.Equipment).Count==0)return true;
  __result=new(instance.Error(__2));return false;
 }
 string Error(MongoId id)=>http.GetBody<object?>(null,BackendErrorCodes.ItemsMissingFromStash,Language.Raid(id));
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 ItemEventRouterResponse Reject(ItemEventRouterResponse output,string msg)=>http.AppendErrorToOutput(output,msg,BackendErrorCodes.ItemsMissingFromStash);
 static bool Check(PmcData __1,object __2,MongoId __3,ItemEventRouterResponse __4,ref ValueTask<ItemEventRouterResponse> __result,out int __state){
  __state=Wallet.Balance(__1.Inventory);
  lock(mutex)if(sync.Stale(__3,__2)){
   __result=new(instance.Reject(__4,Language.Refresh(__3)));
   return false;
  }
  if(!Wallet.Deny(__1.Inventory,__2))return true;
  __result=new(instance.Reject(__4,Language.Raid(__3)));return false;
 }
 static void After(PmcData __1,MongoId __3,int __state,ref ValueTask<ItemEventRouterResponse> __result){
  __result=instance.Finish(__result,__1,__3,__state);
 }
 async ValueTask<ItemEventRouterResponse> Finish(ValueTask<ItemEventRouterResponse> task,PmcData p,MongoId id,int before){
  var output=await task;
  int now=Wallet.Balance(p.Inventory);
  if(now!=before)await Notify(id,now);
  return output;
 }
 async Task Notify(MongoId id,int balance){
  try{await notifications.SendMessageAsync(id,new WsExpansionsBalance{EventIdentifier=new MongoId(),EventType=NotificationEventType.UpdateAccountTarcoinBalance,Balance=balance});}
  catch(Exception e){Console.WriteLine("[TC] "+e.Message);}
 }
}
