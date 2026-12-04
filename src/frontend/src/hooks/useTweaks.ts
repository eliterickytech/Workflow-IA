import { useCallback, useEffect, useState } from 'react'

export interface Tweaks {
  primary: string
  dark: boolean
  density: 'compact' | 'regular' | 'comfy'
  wfStyle: 'soft' | 'solid' | 'outline'
}

export const TWEAK_DEFAULTS: Tweaks = {
  primary: '#0c9abe',
  dark: true,
  density: 'regular',
  wfStyle: 'solid',
}

export const PRIMARY_PRESETS: Record<string, { deep: string; soft: string; grad: string }> = {
  '#0c9abe': { deep: '#0a7d9b', soft: '#e3f5f9', grad: 'linear-gradient(135deg,#087c9c 0%,#1657a5 100%)' },
  '#06d6c4': { deep: '#087c75', soft: '#e0fbf7', grad: 'linear-gradient(135deg,#087c75 0%,#0d6694 100%)' },
  '#1156e0': { deep: '#0c3fb0', soft: '#e6edfc', grad: 'linear-gradient(135deg,#245bc0 0%,#174496 100%)' },
  '#8753de': { deep: '#6b3fc0', soft: '#efe8fb', grad: 'linear-gradient(135deg,#7e48c5 0%,#58379d 100%)' },
}

const STORAGE_KEY = 'pbo-tweaks'

function load(): Tweaks {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    if (raw) return { ...TWEAK_DEFAULTS, ...(JSON.parse(raw) as Partial<Tweaks>) }
  } catch {
    /* ignore */
  }
  return TWEAK_DEFAULTS
}

export function useTweaks() {
  const [tweaks, setTweaks] = useState<Tweaks>(load)

  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(tweaks))
  }, [tweaks])

  const setTweak = useCallback(<K extends keyof Tweaks>(key: K, value: Tweaks[K]) => {
    setTweaks((prev) => ({ ...prev, [key]: value }))
  }, [])

  return { tweaks, setTweak }
}
