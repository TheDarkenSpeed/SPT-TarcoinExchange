using SPTarkov.Server.Core.Routers;
using SPTarkov.Server.Core.Models.Eft.ItemEvent;
using SPTarkov.Server.Core.Models.Spt.Inventory;
using HarmonyLib;
using TarcoinExchange;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Inventory;
using SPTarkov.Server.Core.Services.Commerce;
using SPTarkov.Server.Core.Callbacks;
using SPTarkov.Server.Core.Utils;
using System.Runtime.CompilerServices;
class Program{
 static MongoId stash=new(),gear=new(),id=new();
 static BotBaseInventory inv=new(){Stash=stash,Equipment=gear,Items=[]};
 static PmcData p=new(){Inventory=inv};
 static bool Mock(ref PmcData __result){__result=p;return false;}
 static bool Error(ref string __result){__result="blocked";return false;}
 static T Stub<T>()=>(T)RuntimeHelpers.GetUninitializedObject(typeof(T));
 static Item Add(MongoId parent,int n=0){
  Item x=new(){Id=new(),ParentId=parent.ToString(),Template=n>0?Market.Coin:new MongoId(),Upd=new(){StackObjectsCount=Math.Max(n,1)}};
  inv.Items!.Add(x);return x;
 }
 static void Test(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static int free;
 static bool Grid(ref int[,] __result){__result=new int[1,1];return false;}
 static bool Place(List<Item> __1,string __2,ref FindSlotResult __result){
  bool ok=free>0;
  if(ok){free--;__1[0].ParentId=__2;__1[0].Location=new ItemLocationOrIndex();}
  __result=new FindSlotResult(ok);return false;
 }
 static ItemEventRouterResponse response=null!;
 static bool Output(ref ItemEventRouterResponse __result){__result=response;return false;}
 static bool Skip()=>false;
 static ItemChanges Flush(bool warning=false){
  var d=new ItemChanges{NewItems=[],ChangedItems=[],DeletedItems=[]};
  response=new(){ProfileChanges=new(){[id]=new ProfileChange{Items=d}},Warnings=warning?[new Warning()]:[]};
  Stub<EventOutputHolder>().UpdateOutputProperties(id);
  return d;
 }
 static async Task Main(){
  var h=new Harmony("tests");
  h.Patch(AccessTools.Method(typeof(ProfileHelper),"GetPmcProfile"),new HarmonyMethod(typeof(Program),"Mock"));
  h.Patch(AccessTools.Method(typeof(Runtime),"Error"),new HarmonyMethod(typeof(Program),"Error"));
  h.Patch(AccessTools.Method(typeof(InventoryHelper),"GetStashSlotMap"),new HarmonyMethod(typeof(Program),"Grid"));
  h.Patch(AccessTools.Method(typeof(InventoryHelper),"PlaceItemInContainer"),new HarmonyMethod(typeof(Program),"Place"));
  h.Patch(AccessTools.Method(typeof(EventOutputHolder),"GetOutput"),new HarmonyMethod(typeof(Program),"Output"));
  h.Patch(AccessTools.Method(typeof(EventOutputHolder),"UpdateOutputProperties"),new HarmonyMethod(typeof(Program),"Skip"));
  await new Runtime(Stub<ProfileHelper>(),Stub<InventoryHelper>(),null!,null!).OnLoadAsync(default);
  var shop=Stub<TarcoinStoreService>();
  var bag=Add(stash);var wallet=Add(bag.Id);var secure=Add(gear);
  var a=Add(wallet.Id,9);var b=Add(stash,3);
  Test(shop.GetBalance(id)==12,"12 TC");
  Test(!shop.TrySpend(id,13)&&shop.GetBalance(id)==12,"reject overspend");
  Test(shop.TrySpend(id,5)&&shop.GetBalance(id)==7&&a.Upd!.StackObjectsCount==7&&!inv.Items!.Contains(b),"12-5=7");
  var first=Flush();
  Test(first.DeletedItems.Single().Id==b.Id&&first.ChangedItems!.Single().Id==a.Id,"mixed event");
  bool Move(Item i,MongoId target)=>Wallet.Deny(inv,new InventoryMoveRequestData{Item=i.Id,To=new(){Id=target.ToString()}});
  Test(Move(a,gear)&&Move(wallet,secure.Id)&&Move(bag,gear),"loose, wallet, nested");
  Test(!Move(wallet,stash)&&!Move(a,bag.Id),"stash moves allowed");
  Test(Wallet.Deny(inv,new InventorySplitRequestData{SplitItem=a.Id,Count=1,Container=new(){Id=secure.Id.ToString()}}),"split");
  Test(Wallet.Deny(inv,new InventorySwapRequestData{Item=secure.Id,Item2=bag.Id,To=new(){Id=stash.ToString()},To2=new(){Id=gear.ToString()}}),"swap");
  Test(Wallet.Deny(inv,new InventorySortRequestData{ChangedItems=[bag with {ParentId=secure.Id.ToString()}]}),"sort");
  bag.ParentId=gear.ToString();
  Test(await Stub<MatchCallbacks>().StartLocalRaidAsync("",null!,id,default)=="blocked","raid blocked");
  bag.ParentId=stash.ToString();
  Test(await shop.DepositCarriedTarcoinsAsync(id,p)==0&&shop.GetBalance(id)==7,"stash protected after raid");
  var looted=Add(secure.Id,3);
  Test(Runtime.Collect(p,p)==3&&Runtime.Collect(p,p)==0&&p.TarCoinBalance==3&&shop.GetBalance(id)==7,"loot once");
  Test(shop.TrySpend(id,7)&&shop.GetBalance(id)==0,"zero");
  Flush();
  var big=Add(wallet.Id,1500);
  Test(shop.TrySpend(id,1000),"1500 wallet purchase");
  var change=Flush();
  Test(change.DeletedItems.Count==0&&change.ChangedItems!.Single().Upd!.StackObjectsCount==500,"wallet 1500 to 500");
  var loose=Add(stash,600);
  Test(shop.TrySpend(id,1000),"600+500");
  var sync=(Sync)AccessTools.Field(typeof(Runtime),"sync").GetValue(null)!;
  Test(sync.Stale(id,new InventoryMergeRequestData{Item=big.Id,With=loose.Id}),"block stale merge");
  Test(!sync.Stale(new MongoId(),new InventoryMoveRequestData{Item=loose.Id}),"isolate sessions");
  Flush(true);
  var mixed=Flush();
  Test(mixed.DeletedItems.Single().Id==big.Id&&mixed.ChangedItems!.Single().Id==loose.Id&&Wallet.Count(loose)==100,"retry del wallet change loose 100");
  var empty=Flush();
  Test(empty.ChangedItems!.Count==0&&empty.DeletedItems.Count==0,"no duplicate");
  Test(shop.TrySpend(id,50)&&shop.TrySpend(id,50)&&Flush().DeletedItems.Single().Id==loose.Id,"combined purchases");
  var prep=AccessTools.Method(typeof(Runtime),"Prepare");
  p.TarCoinBalance=100003;
  prep.Invoke(null,[id]);
  Test(p.TarCoinBalance==100003&&shop.GetBalance(id)==0,"full stash preserves pending");
  free=1;prep.Invoke(null,[id]);
  Test(p.TarCoinBalance==3&&shop.GetBalance(id)==100000,"partial migration");
  free=2;prep.Invoke(null,[id]);prep.Invoke(null,[id]);
  Test(p.TarCoinBalance==0&&shop.GetBalance(id)==100003,"no double migration");
  var clone=p with {};
  AccessTools.Method(typeof(Runtime),"Display").Invoke(null,[new List<PmcData>{clone}]);
  Test(clone.TarCoinBalance==100003&&p.TarCoinBalance==0,"only display copy mirrors stash");
 }
}
