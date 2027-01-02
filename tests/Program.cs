using SPTarkov.Server.Core.Models.Eft.Trade;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Commerce;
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
 static int denied;
 static bool Deny(){denied++;return false;}
 static void CheckTrades(Harmony h){
  int[] prices=[10500,105,94];
  var rub=SPTarkov.Server.Core.Models.Enums.ItemTpl.MONEY_ROUBLES;
  var a=new Item{Id=new(),Template=rub,Upd=new(){StackObjectsCount=6000}};
  var b=new Item{Id=new(),Template=rub,Upd=new(){StackObjectsCount=4500}};
  var bag=new BotBaseInventory{Items=[a,b]};
  var offer=TradeGuard.Offer(0);
  bool Pay(int n,double cost)=>TradeGuard.Valid(offer,n,[new(){Id=a.Id,Count=cost}],bag,prices);
  Test(!Pay(204523,0),"reported ALL overflow");
  Test(!Pay(1,0)&&!Pay(1,-1)&&!Pay(1,double.NaN),"invalid payments");
  Test(!Pay(1,10000)&&!Pay(1,11000),"stale rates");
  Test(!Pay(2,21000),"insufficient funds");
  Test(Pay(1,10500),"aggregate payment");
  Test(TradeGuard.Valid(offer,1,[new(){Id=a.Id,Count=6000},new(){Id=b.Id,Count=4500}],bag,prices),"split payment");
  Test(!TradeGuard.Valid(offer,1,null,bag,prices),"missing payment");
  Test(TradeGuard.Valid(new MongoId(),1,null,null,[]),"unrelated offer");
  a.Upd!.StackObjectsCount=1100000000;
  Test(Pay(100000,1050000000)&&!Pay(100001,1050010500),"purchase boundary");
  Test(TradeGuard.Limit(10000000)==200,"high custom rate");
  a.Template=SPTarkov.Server.Core.Models.Enums.ItemTpl.MONEY_DOLLARS;
  Test(!Pay(1,10500)&&TradeGuard.Valid(TradeGuard.Offer(1),1,[new(){Id=a.Id,Count=105}],bag,prices),"currency check USD");
  a.Template=SPTarkov.Server.Core.Models.Enums.ItemTpl.MONEY_EUROS;
  Test(TradeGuard.Valid(TradeGuard.Offer(2),1,[new(){Id=a.Id,Count=94}],bag,prices),"EUR");
  var patch=AccessTools.Method(typeof(Runtime),"Reject");
  h.Patch(patch,new HarmonyMethod(typeof(Program),"Deny"));
  var listing=Stub<RagfairOffer>();listing.Root=offer;
  var request=Stub<OfferRequest>();request.Count=204523;request.Items=[];
  AccessTools.Method(typeof(TradeController),"BuyTraderItemFromRagfair").Invoke(Stub<TradeController>(),[id,p,listing,request,new ItemEventRouterResponse()]);
  Test(denied==1,"flea hook blocked before stock update");
  Stub<TradeHelper>().BuyItem(p,new(){ItemId=offer,Count=204523,SchemeItems=[]},id,false,new());
  Test(denied==2,"direct hook blocked before delivery");
  h.Unpatch(patch,HarmonyPatchType.Prefix,h.Id);
 }
 static void CheckPrestige(){
  var other=new MongoId();
  PrestigeElement Level(params MongoId[] ids)=>new(){TransferConfigs=new(){StashConfig=new(){
   XCellCount=8,YCellCount=3,Filters=new(){IncludedItems=[..ids],ExcludedItems=[other]}}}};
  var levels=new Prestige{Elements=[Level(other),Level(other,Market.Coin),Level(),new()]};
  var first=levels.Elements[0].TransferConfigs.StashConfig;
  Test(Market.AllowPrestige(levels)==1,"prestige one enabled");
  Test(first.Filters.IncludedItems.SequenceEqual(new[]{other,Market.Coin})&&first.Filters.ExcludedItems.SequenceEqual(new[]{other}),"preserve filters");
  Test(first.XCellCount==8&&first.YCellCount==3,"unchanged transfer dimensions");
  Test(Market.AllowPrestige(levels)==0&&levels.Elements[1].TransferConfigs.StashConfig.Filters.IncludedItems.Count==2,"no duplicate prestige entries");
  Test(levels.Elements[2].TransferConfigs.StashConfig.Filters.IncludedItems.Count==0&&Market.AllowPrestige(null)==0,"empty or missing filters");
  if(Environment.GetEnvironmentVariable("TC_PRESTIGE_JSON") is string file){
   var data=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
   var list=data["elements"]!.AsArray();
   foreach(var row in list){row!.AsObject().Remove("conditions");row.AsObject().Remove("rewards");}
   var db=System.Text.Json.JsonSerializer.Deserialize<Prestige>(data.ToJsonString(),new System.Text.Json.JsonSerializerOptions{Converters={new SPTarkov.Server.Core.Utils.Json.Converters.StringToMongoIdConverter()}})!;
   int n=Market.AllowPrestige(db);
   Test(db.Elements.Count==6&&n==1&&db.Elements.All(x=>x.TransferConfigs.StashConfig.Filters.IncludedItems.Count(t=>t==Market.Coin)==1),"SPT 5.0.1 six prestige levels");
  }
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
  CheckTrades(h);
  CheckPrestige();
  var other=new MongoId();
  var locales=Stub<DataCallbacks>();
  foreach(var n in new[]{"GetLocalesGlobal","GetLocalesMenu"})
   h.Patch(AccessTools.Method(typeof(DataCallbacks),n),new HarmonyMethod(typeof(Program),"Skip"));
  Test(!Language.Russian(id)&&Language.Raid(id).StartsWith("You"),"default EN");
  await locales.GetLocalesMenu("/client/menu/locale/ru",null!,id);
  Test(Language.Russian(id)&&!Language.Russian(other),"menu RU, separate players");
  await locales.GetLocalesGlobal("/client/locale/de",null!,id);
  Test(!Language.Russian(id),"German fallback");
  await locales.GetLocalesGlobal("/client/locale/ru-RU",null!,id);
  await locales.GetLocalesMenu("/client/menu/locale/en",null!,id);
  Test(Language.Russian(id)&&Language.Refresh(id).Contains("предмет"),"global locale takes priority");
  Language.Select(id,"spt tc en");
  Test(!Language.Russian(id)&&Language.Refresh(id).Contains("bandage"),"manual English");
  var en=Language.Status(id,670,0,0,[10000,100,90]);
  Test(en.Contains("670 TC")&&en.Contains("10000 RUB")&&!en.Any(c=>c>=0x400&&c<=0x4ff),"English status");
  Language.Select(id,"spt tc auto");
  Test(Language.Russian(id)&&Language.Status(id,670,0,0,[]).Contains("недоступен"),"restore auto");
  Language.Configure("EN");
  Test(!Language.Russian(id)&&Language.Help.Contains("balance"),"force English");
  Language.Select(id,"spt tc ru");
  Test(Language.Russian(id)&&Language.Raid(id).Contains("рейд"),"manual Russian");
  Language.Select(id,"spt tc auto");
  Language.Configure("ru");
  Test(Language.Russian(other)&&Language.Help.Contains("баланс"),"force Russian");
  var old=System.Text.Json.JsonSerializer.Deserialize<Rates>("""{"RUB":3333,"USD":51,"EUR":55,"Hours":5,"Percent":0}""")!;
  Language.Configure(old.Language);
  Test(old.Language=="auto"&&old.Prices(0)[0]==3333&&!Language.Russian(other),"old rates.json");
  await locales.GetLocalesGlobal("/client/locale/en",null!,id);
  Test(!Language.Russian(id),"switch client back to English");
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
