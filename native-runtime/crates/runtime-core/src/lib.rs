//! Clean-room, backend-neutral lifecycle primitives for NKK Runtime.
//! This crate does not load APKs or execute Android bytecode yet.

pub mod apk;
pub mod dex;
pub mod manifest;

use std::fmt;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum RuntimeState {
    Created,
    Starting,
    Ready,
    Running,
    Stopping,
    Stopped,
    Failed,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum TransitionError {
    Invalid {
        from: RuntimeState,
        to: RuntimeState,
    },
}

impl fmt::Display for TransitionError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::Invalid { from, to } => {
                write!(f, "invalid runtime state transition: {from:?} -> {to:?}")
            }
        }
    }
}

impl std::error::Error for TransitionError {}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct RuntimeLifecycle {
    state: RuntimeState,
}

impl Default for RuntimeLifecycle {
    fn default() -> Self {
        Self::new()
    }
}

impl RuntimeLifecycle {
    #[must_use]
    pub const fn new() -> Self {
        Self {
            state: RuntimeState::Created,
        }
    }

    #[must_use]
    pub const fn state(&self) -> RuntimeState {
        self.state
    }

    pub fn transition(&mut self, next: RuntimeState) -> Result<(), TransitionError> {
        use RuntimeState::{Created, Failed, Ready, Running, Starting, Stopped, Stopping};

        let allowed = matches!(
            (self.state, next),
            (Created, Starting)
                | (Starting, Ready)
                | (Starting, Failed)
                | (Ready, Running)
                | (Ready, Stopping)
                | (Running, Stopping)
                | (Running, Failed)
                | (Stopping, Stopped)
                | (Stopping, Failed)
        );

        if !allowed {
            return Err(TransitionError::Invalid {
                from: self.state,
                to: next,
            });
        }

        self.state = next;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn valid_start_run_and_stop_sequence() {
        let mut life = RuntimeLifecycle::new();
        life.transition(RuntimeState::Starting).unwrap();
        life.transition(RuntimeState::Ready).unwrap();
        life.transition(RuntimeState::Running).unwrap();
        life.transition(RuntimeState::Stopping).unwrap();
        life.transition(RuntimeState::Stopped).unwrap();
        assert_eq!(life.state(), RuntimeState::Stopped);
    }

    #[test]
    fn startup_failure_is_recordable() {
        let mut life = RuntimeLifecycle::new();
        life.transition(RuntimeState::Starting).unwrap();
        life.transition(RuntimeState::Failed).unwrap();
        assert_eq!(life.state(), RuntimeState::Failed);
    }

    #[test]
    fn invalid_transition_is_rejected_without_state_change() {
        let mut life = RuntimeLifecycle::new();
        assert!(matches!(
            life.transition(RuntimeState::Running),
            Err(TransitionError::Invalid { .. })
        ));
        assert_eq!(life.state(), RuntimeState::Created);
    }

    #[test]
    fn stopped_runtime_cannot_be_restarted() {
        let mut life = RuntimeLifecycle::new();
        life.transition(RuntimeState::Starting).unwrap();
        life.transition(RuntimeState::Ready).unwrap();
        life.transition(RuntimeState::Stopping).unwrap();
        life.transition(RuntimeState::Stopped).unwrap();
        assert!(life.transition(RuntimeState::Starting).is_err());
    }
}
