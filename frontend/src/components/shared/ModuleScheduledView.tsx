import { CalendarClock } from "lucide-react";
import { PageHeader } from "@/components/shared/PageHeader";
import { Card, CardContent } from "@/components/ui/card";

interface ModuleScheduledViewProps {
  title: string;
  description: string;
  scheduledPhase: string;
  plannedCapabilities: string[];
}

export function ModuleScheduledView({
  title,
  description,
  scheduledPhase,
  plannedCapabilities,
}: ModuleScheduledViewProps) {
  return (
    <div className="space-y-6">
      <PageHeader title={title} description={description} badgeText={scheduledPhase} />
      <Card>
        <CardContent className="flex items-start gap-3 py-6">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-md border border-slate-200 bg-slate-50 text-slate-700">
            <CalendarClock className="h-5 w-5" />
          </div>
          <div className="space-y-2">
            <h2 className="text-sm font-semibold text-slate-900">
              Module Scheduled for {scheduledPhase}
            </h2>
            <p className="text-sm text-slate-600">
              To maintain strict backend integration (no hardcoded KPIs or mock workflows), this workspace will activate once its database queries and API endpoints are built in{" "}
              <span className="font-medium text-slate-900">{scheduledPhase}</span>.
            </p>
            <ul className="list-disc space-y-1 pl-5 text-xs text-slate-600">
              {plannedCapabilities.map((item) => (
                <li key={item}>{item}</li>
              ))}
            </ul>
          </div>
        </CardContent>
      </Card>
    </div>
  );
}
