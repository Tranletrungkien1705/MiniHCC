import React from 'react'
import { SuitePendingStage, useSuiteChrome, useSuiteMotionPolicy } from './suiteMotion.jsx'
import './hccMotion.css'

export function HccChrome({ mode, children }) {
  const ref = useSuiteChrome()
  const policy = useSuiteMotionPolicy()
  return <div ref={ref} className="vsky-shell hcc-motion-root" data-suite-motion-root="" data-hcc-mode={mode} data-hcc-motion={(policy & 2) ? 'on' : 'off'}>{children}</div>
}
export function HccPending({ full = false, compact = false, scene = 'care', label, announce = true }) {
  return <SuitePendingStage full={full} compact={compact} scene={scene} label={label} announce={announce} brand={full ? 'MiniHCC' : undefined} className="hcc-pending" />
}
