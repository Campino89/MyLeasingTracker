namespace MyLeasingTracker;
public record Reading(DateTime Date, double Km);
public record LeaseResult(double Target, double Remaining, double? Forecast, double? Monthly);
public static class Lease
{
 public static LeaseResult Calculate(DateTime start, int months, double annual, double initial, double odometer, DateTime date)
 {
  if(months<=0 || annual<=0 || initial<0 || odometer<initial || date.Date<start.Date) throw new ArgumentException("Ungültige Vertrags- oder Kilometerdaten.");
  var end=start.Date.AddMonths(months); var days=(end-start.Date).TotalDays; var elapsed=(date.Date-start.Date).TotalDays; var used=odometer-initial; var budget=annual*months/12;
  return new(budget*Math.Min(elapsed/days,1),budget-used,elapsed>0?used/elapsed*days:null,elapsed<days?(budget-used)/(days-elapsed)*30.4375:null);
 }
}
