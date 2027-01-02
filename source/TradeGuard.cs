using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
namespace TarcoinExchange;

public static class TradeGuard {
 public static MongoId Offer(int i)=>new("67a0c011eeee22220000000"+i);
 static readonly MongoId[] offers=[Offer(0),Offer(1),Offer(2)];
 static readonly MongoId[] money=[ItemTpl.MONEY_ROUBLES,ItemTpl.MONEY_DOLLARS,ItemTpl.MONEY_EUROS];
 // Leave headroom for client-side rounding and never exceed one stack.
 public static int Limit(int price)=>price<1?0:Math.Min(100000,2_000_000_000/price);
 public static bool Valid(MongoId offer,int? quantity,List<IdWithCount>? payment,BotBaseInventory? inv,int[] prices){
  int i=Array.IndexOf(offers,offer);
  if(i<0)return true;
  if(prices.Length!=3||quantity is not int count||count<1||count>Limit(prices[i]))return false;
  long expected=(long)prices[i]*count;
  if(payment is not {Count:>0}||inv?.Items is not {} items)return false;
  var currency=money[i];
  var stacks=new HashSet<MongoId>();
  long available=0;
  foreach(var item in items){
   if(item.Template!=currency||item.Upd?.PinLockState==PinLockState.Locked)continue;
   double n=item.Upd?.StackObjectsCount??1;
   if(!(n>=1&&n<=int.MaxValue)||n!=Math.Truncate(n)||!stacks.Add(item.Id))return false;
   available+=(long)n;
  }
  if(available<expected)return false;
  long remaining=expected;
  foreach(var line in payment){
   if(line?.Count is not double amount||!(amount>0&&amount<=remaining)||amount!=Math.Truncate(amount))return false;
   // SPT accepts either the currency template or an inventory stack id.
   if(line.Id!=currency&&!stacks.Contains(line.Id))return false;
   remaining-=(long)amount;
  }
  return remaining==0;
 }
}
