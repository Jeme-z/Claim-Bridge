import { zodResolver } from "@hookform/resolvers/zod";
import { ArrowLeft, KeyRound } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { Link } from "react-router-dom";
import { z } from "zod";
import { ErrorBanner } from "@/components/shared/FeedbackStates";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input, Label } from "@/components/ui/input";
import { apiRequest } from "@/lib/api";
import type { ForgotPasswordResponse } from "./authTypes";

const forgotSchema = z.object({
  email: z.string().email("Enter a valid corporate email address."),
});

const resetSchema = z.object({
  email: z.string().email("Enter a valid corporate email address."),
  token: z.string().min(1, "Reset token is required."),
  newPassword: z
    .string()
    .min(10, "Password must be at least 10 characters.")
    .max(128),
});

export function ForgotPasswordPage() {
  const [result, setResult] = useState<ForgotPasswordResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof forgotSchema>>({
    resolver: zodResolver(forgotSchema),
  });

  const onSubmit = async (values: z.infer<typeof forgotSchema>) => {
    setError(null);
    try {
      const response = await apiRequest<ForgotPasswordResponse>("/api/auth/forgot-password", {
        method: "POST",
        body: JSON.stringify(values),
      });
      setResult(response);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to submit request.");
    }
  };

  return (
    <div className="flex min-h-screen flex-col justify-center bg-slate-50 px-4 py-10">
      <div className="mx-auto w-full max-w-md space-y-4">
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center gap-2 text-base">
              <KeyRound className="h-4 w-4 text-slate-500" />
              Request Password Reset
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {error && <ErrorBanner message={error} />}
            {result && (
              <div className="space-y-2 rounded-md border border-emerald-200 bg-emerald-50 p-3 text-xs text-emerald-900">
                <p>{result.message}</p>
                {result.developmentResetToken && (
                  <div className="rounded border border-emerald-300 bg-white p-2 font-mono text-[11px] break-all">
                    <span className="block font-sans font-semibold text-slate-700">
                      Development Reset Token:
                    </span>
                    {result.developmentResetToken}
                  </div>
                )}
                <Link to="/reset-password" className="inline-block font-semibold text-blue-700 hover:underline">
                  Proceed to Reset Password →
                </Link>
              </div>
            )}

            <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
              <div className="space-y-1.5">
                <Label htmlFor="forgot-email">Corporate Email</Label>
                <Input id="forgot-email" type="email" {...register("email")} />
                {errors.email && (
                  <p className="text-xs text-rose-600">{errors.email.message}</p>
                )}
              </div>
              <Button type="submit" className="w-full" disabled={isSubmitting}>
                {isSubmitting ? "Submitting..." : "Generate Reset Instructions"}
              </Button>
            </form>

            <div className="pt-2 text-xs">
              <Link to="/login" className="inline-flex items-center gap-1 text-slate-600 hover:text-slate-900">
                <ArrowLeft className="h-3.5 w-3.5" />
                Back to sign in
              </Link>
            </div>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

export function ResetPasswordPage() {
  const [success, setSuccess] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<z.infer<typeof resetSchema>>({
    resolver: zodResolver(resetSchema),
  });

  const onSubmit = async (values: z.infer<typeof resetSchema>) => {
    setError(null);
    try {
      await apiRequest<void>("/api/auth/reset-password", {
        method: "POST",
        body: JSON.stringify(values),
      });
      setSuccess(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Password reset failed.");
    }
  };

  return (
    <div className="flex min-h-screen flex-col justify-center bg-slate-50 px-4 py-10">
      <div className="mx-auto w-full max-w-md">
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center gap-2 text-base">
              <KeyRound className="h-4 w-4 text-slate-500" />
              Complete Password Reset
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            {error && <ErrorBanner message={error} />}
            {success ? (
              <div className="space-y-3 rounded-md border border-emerald-200 bg-emerald-50 p-4 text-sm text-emerald-900">
                <p className="font-medium">Password updated successfully.</p>
                <Link to="/login" className="inline-block text-xs font-semibold text-blue-700 hover:underline">
                  Sign in with your new password →
                </Link>
              </div>
            ) : (
              <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
                <div className="space-y-1.5">
                  <Label htmlFor="reset-email">Corporate Email</Label>
                  <Input id="reset-email" type="email" {...register("email")} />
                  {errors.email && (
                    <p className="text-xs text-rose-600">{errors.email.message}</p>
                  )}
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="reset-token">Reset Token</Label>
                  <Input id="reset-token" type="text" {...register("token")} />
                  {errors.token && (
                    <p className="text-xs text-rose-600">{errors.token.message}</p>
                  )}
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="reset-password">New Password</Label>
                  <Input id="reset-password" type="password" {...register("newPassword")} />
                  {errors.newPassword && (
                    <p className="text-xs text-rose-600">{errors.newPassword.message}</p>
                  )}
                </div>
                <Button type="submit" className="w-full" disabled={isSubmitting}>
                  {isSubmitting ? "Updating password..." : "Reset Password"}
                </Button>
              </form>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
