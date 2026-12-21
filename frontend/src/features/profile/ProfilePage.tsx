import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { Camera, Mail, MapPin, Trash2 } from 'lucide-react'
import { useRef } from 'react'
import { useForm } from 'react-hook-form'
import { FormField } from '@/components/forms/FormField'
import { Avatar } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useToast } from '@/components/ui/toast'
import { authApi } from '@/features/auth/authApi'
import { useAuth } from '@/features/auth/AuthProvider'
import { profileSchema, type ProfileValues } from '@/features/auth/schemas'
import { toApiError } from '@/services/apiClient'

const MAX_PHOTO_BYTES = 2 * 1024 * 1024
const PHOTO_TYPES = ['image/jpeg', 'image/png', 'image/webp']

export function ProfilePage() {
  const { user, setUser } = useAuth()
  const toast = useToast()
  const fileInput = useRef<HTMLInputElement>(null)
  const { register, handleSubmit, reset, formState: { errors, isDirty } } = useForm<ProfileValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: {
      firstName: user?.firstName ?? '',
      lastName: user?.lastName ?? '',
      phoneNumber: user?.phoneNumber ?? '',
      homeCity: user?.homeCity ?? '',
      bio: user?.bio ?? '',
      preferredCurrency: user?.preferredCurrency ?? 'INR',
    },
  })

  const save = useMutation({
    mutationFn: (v: ProfileValues) =>
      authApi.updateProfile({ ...v, phoneNumber: v.phoneNumber || null, homeCity: v.homeCity || null, bio: v.bio || null }),
    onSuccess: (updated) => {
      setUser(updated)
      toast.success('Profile saved.')
      reset({
        firstName: updated.firstName, lastName: updated.lastName, phoneNumber: updated.phoneNumber ?? '',
        homeCity: updated.homeCity ?? '', bio: updated.bio ?? '', preferredCurrency: updated.preferredCurrency,
      })
    },
  })

  const upload = useMutation({
    mutationFn: authApi.uploadPhoto,
    onSuccess: (updated) => { setUser(updated); toast.success('Profile photo updated.') },
    onError: (e) => toast.error(toApiError(e).message),
  })
  const removePhoto = useMutation({
    mutationFn: authApi.removePhoto,
    onSuccess: (updated) => { setUser(updated); toast.success('Profile photo removed.') },
    onError: (e) => toast.error(toApiError(e).message),
  })

  const choose = (file: File | undefined) => {
    if (!file) return
    if (!PHOTO_TYPES.includes(file.type)) { toast.error('Choose a JPG, PNG or WebP image.'); return }
    if (file.size > MAX_PHOTO_BYTES) { toast.error('The photo must be 2 MB or smaller.'); return }
    upload.mutate(file)
  }

  if (!user) return null
  const photoBusy = upload.isPending || removePhoto.isPending

  return (
    <div className="mx-auto grid max-w-3xl gap-5">
      <Card className="overflow-hidden">
        <div className="h-28 bg-gradient-to-r from-primary/80 via-primary/50 to-primary/20" aria-hidden />
        <div className="flex flex-wrap items-end gap-4 px-6 pb-6">
          <div className="relative -mt-14">
            <Avatar user={user} className="size-28 border-4 border-card text-3xl shadow-md" />
            <button
              type="button" aria-label="Change profile photo" disabled={photoBusy} onClick={() => fileInput.current?.click()}
              className="absolute bottom-0 right-0 grid size-9 place-items-center rounded-full border-2 border-card bg-primary text-primary-foreground shadow transition-colors hover:bg-primary/90 focus-visible:outline-2 focus-visible:outline-ring disabled:opacity-50"
            >
              <Camera className="size-4" aria-hidden />
            </button>
            <input
              ref={fileInput} type="file" accept={PHOTO_TYPES.join(',')} className="sr-only" aria-label="Profile photo file" tabIndex={-1}
              onChange={(e) => { choose(e.target.files?.[0]); e.target.value = '' }}
            />
          </div>
          <div className="min-w-0 flex-1 pt-2">
            <h1 className="truncate text-2xl font-semibold tracking-tight">{user.firstName} {user.lastName}</h1>
            <p className="mt-1 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm text-muted-foreground">
              <span className="flex items-center gap-1.5"><Mail className="size-4" aria-hidden />{user.email}</span>
              {user.homeCity && <span className="flex items-center gap-1.5"><MapPin className="size-4" aria-hidden />{user.homeCity}</span>}
            </p>
          </div>
          <div className="flex gap-2">
            <Button variant="outline" size="sm" disabled={photoBusy} onClick={() => fileInput.current?.click()}>
              <Camera className="size-4" aria-hidden /> {upload.isPending ? 'Uploading…' : user.photoUpdatedAtUtc ? 'Change photo' : 'Upload photo'}
            </Button>
            {user.photoUpdatedAtUtc && (
              <Button variant="ghost" size="sm" disabled={photoBusy} onClick={() => removePhoto.mutate()}>
                <Trash2 className="size-4" aria-hidden /> Remove
              </Button>
            )}
          </div>
          <p className="basis-full text-xs text-muted-foreground">JPG, PNG or WebP, up to 2 MB. Only you can see your photo.</p>
        </div>
      </Card>

      <form onSubmit={handleSubmit((v) => save.mutate(v))} noValidate className="grid gap-5" aria-label="Profile details">
        {save.isError && <p role="alert" className="rounded-lg bg-destructive/10 p-3 text-sm text-destructive">{toApiError(save.error).message}</p>}
        <Card>
          <CardHeader><CardTitle>Personal details</CardTitle></CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            <FormField label="First name" error={errors.firstName?.message} {...register('firstName')} />
            <FormField label="Last name" error={errors.lastName?.message} {...register('lastName')} />
            <FormField label="Phone" type="tel" error={errors.phoneNumber?.message} {...register('phoneNumber')} />
            <FormField label="Home city" error={errors.homeCity?.message} {...register('homeCity')} />
            <div className="sm:col-span-2">
              <FormField label="Bio" placeholder="A line about how you like to travel" error={errors.bio?.message} {...register('bio')} />
            </div>
          </CardContent>
        </Card>
        <Card>
          <CardHeader><CardTitle>Travel preferences</CardTitle></CardHeader>
          <CardContent className="grid gap-4 sm:grid-cols-2">
            <FormField label="Preferred currency" maxLength={3} error={errors.preferredCurrency?.message} {...register('preferredCurrency')} />
            <p className="self-end pb-2 text-sm text-muted-foreground">Used as the default when you plan a trip.</p>
          </CardContent>
        </Card>
        <div className="flex justify-end">
          <Button type="submit" disabled={save.isPending || !isDirty}>{save.isPending ? 'Saving…' : 'Save changes'}</Button>
        </div>
      </form>
    </div>
  )
}
