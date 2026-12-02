use std::env;
use std::path::{Path, PathBuf};
use std::process::{Command, ExitCode, Stdio};

const APP_NAME: &str = "NKK Runtime Manager";

struct SdkTools {
    emulator: PathBuf,
    adb: PathBuf,
}

impl SdkTools {
    fn discover() -> Result<Self, String> {
        let sdk = env::var_os("ANDROID_SDK_ROOT")
            .or_else(|| env::var_os("ANDROID_HOME"))
            .map(PathBuf::from)
            .ok_or_else(|| "Set ANDROID_SDK_ROOT to your Android SDK directory.".to_string())?;

        let exe = if cfg!(windows) { ".exe" } else { "" };
        let emulator = sdk.join("emulator").join(format!("emulator{exe}"));
        let adb = sdk.join("platform-tools").join(format!("adb{exe}"));

        if !emulator.is_file() {
            return Err(format!(
                "Android Emulator not found: {}",
                emulator.display()
            ));
        }
        if !adb.is_file() {
            return Err(format!("ADB not found: {}", adb.display()));
        }
        Ok(Self { emulator, adb })
    }

    fn run(program: &Path, args: &[String]) -> Result<ExitCode, String> {
        let status = Command::new(program)
            .args(args)
            .stdin(Stdio::null())
            .status()
            .map_err(|e| format!("Could not start {}: {e}", program.display()))?;
        Ok(if status.success() {
            ExitCode::SUCCESS
        } else {
            ExitCode::FAILURE
        })
    }

    fn spawn(program: &Path, args: &[String]) -> Result<(), String> {
        Command::new(program)
            .args(args)
            .stdin(Stdio::null())
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .spawn()
            .map(|_| ())
            .map_err(|e| format!("Could not launch {}: {e}", program.display()))
    }

    fn capture(program: &Path, args: &[&str]) -> Result<String, String> {
        let output = Command::new(program)
            .args(args)
            .stdin(Stdio::null())
            .output()
            .map_err(|e| format!("Could not start {}: {e}", program.display()))?;
        if !output.status.success() {
            return Err(String::from_utf8_lossy(&output.stderr).trim().to_string());
        }
        Ok(String::from_utf8_lossy(&output.stdout).into_owned())
    }
}

fn usage() {
    println!("{APP_NAME} 0.1.0");
    println!("NKK-owned Windows host manager for an Android SDK system image.");
    println!();
    println!("Usage:");
    println!("  nkk-runtime doctor");
    println!("  nkk-runtime avds");
    println!("  nkk-runtime devices");
    println!("  nkk-runtime wait <adb-serial>");
    println!("  nkk-runtime start <avd-name>");
    println!("  nkk-runtime stop <adb-serial>");
    println!("  nkk-runtime install <adb-serial> <apk-path>");
    println!("  nkk-runtime launch <adb-serial> <package-name> [activity]");
    println!("  nkk-runtime logcat <adb-serial>");
}

fn main() -> ExitCode {
    let mut args = env::args().skip(1);
    let Some(command) = args.next() else {
        usage();
        return ExitCode::SUCCESS;
    };

    let tools = match SdkTools::discover() {
        Ok(tools) => tools,
        Err(error) => {
            eprintln!("{APP_NAME}: {error}");
            return ExitCode::FAILURE;
        }
    };

    let rest: Vec<String> = args.collect();
    match command.as_str() {
        "doctor" => {
            println!("{APP_NAME}: Android SDK tools found.");
            println!("Emulator: {}", tools.emulator.display());
            println!("ADB: {}", tools.adb.display());
            match SdkTools::capture(&tools.emulator, &["-accel-check"]) {
                Ok(result) => println!("{result}"),
                Err(error) => {
                    eprintln!("Acceleration check failed: {error}");
                    return ExitCode::FAILURE;
                }
            }
            ExitCode::SUCCESS
        }
        "avds" => match SdkTools::capture(&tools.emulator, &["-list-avds"]) {
            Ok(result) => {
                print!("{result}");
                ExitCode::SUCCESS
            }
            Err(error) => {
                eprintln!("{error}");
                ExitCode::FAILURE
            }
        },
        "devices" => match SdkTools::capture(&tools.adb, &["devices", "-l"]) {
            Ok(result) => {
                print!("{result}");
                ExitCode::SUCCESS
            }
            Err(error) => {
                eprintln!("{error}");
                ExitCode::FAILURE
            }
        },
        "start" if rest.len() == 1 => {
            let avd = &rest[0];
            if avd.is_empty() || avd.starts_with('-') {
                eprintln!("Invalid AVD name.");
                return ExitCode::FAILURE;
            }
            let args = vec![
                "-avd".to_string(),
                avd.clone(),
                "-no-boot-anim".to_string(),
                "-accel".to_string(),
                "auto".to_string(),
            ];
            match SdkTools::spawn(&tools.emulator, &args) {
                Ok(()) => {
                    println!("Started Android virtual device: {avd}");
                    ExitCode::SUCCESS
                }
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        "wait" if rest.len() == 1 => {
            let args = vec![
                "-s".to_string(),
                rest[0].clone(),
                "wait-for-device".to_string(),
            ];
            match SdkTools::run(&tools.adb, &args) {
                Ok(code) => code,
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        "stop" if rest.len() == 1 => {
            let args = vec![
                "-s".to_string(),
                rest[0].clone(),
                "emu".to_string(),
                "kill".to_string(),
            ];
            match SdkTools::run(&tools.adb, &args) {
                Ok(code) => code,
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        "install" if rest.len() == 2 => {
            let apk = Path::new(&rest[1]);
            if !apk.is_file() {
                eprintln!("APK file does not exist: {}", apk.display());
                return ExitCode::FAILURE;
            }
            let wait_args = vec![
                "-s".to_string(),
                rest[0].clone(),
                "wait-for-device".to_string(),
            ];
            if let Err(error) = SdkTools::run(&tools.adb, &wait_args) {
                eprintln!("{error}");
                return ExitCode::FAILURE;
            }
            let args = vec![
                "-s".to_string(),
                rest[0].clone(),
                "install".to_string(),
                "-r".to_string(),
                apk.to_string_lossy().into_owned(),
            ];
            match SdkTools::run(&tools.adb, &args) {
                Ok(code) => code,
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        "launch" if rest.len() == 2 || rest.len() == 3 => {
            let args = if rest.len() == 3 {
                vec![
                    "-s".to_string(),
                    rest[0].clone(),
                    "shell".to_string(),
                    "am".to_string(),
                    "start".to_string(),
                    "-n".to_string(),
                    format!("{}/{}", rest[1], rest[2]),
                ]
            } else {
                vec![
                    "-s".to_string(),
                    rest[0].clone(),
                    "shell".to_string(),
                    "monkey".to_string(),
                    "-p".to_string(),
                    rest[1].clone(),
                    "-c".to_string(),
                    "android.intent.category.LAUNCHER".to_string(),
                    "1".to_string(),
                ]
            };
            match SdkTools::run(&tools.adb, &args) {
                Ok(code) => code,
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        "logcat" if rest.len() == 1 => {
            let args = vec!["-s".to_string(), rest[0].clone(), "logcat".to_string()];
            match SdkTools::run(&tools.adb, &args) {
                Ok(code) => code,
                Err(error) => {
                    eprintln!("{error}");
                    ExitCode::FAILURE
                }
            }
        }
        _ => {
            usage();
            ExitCode::FAILURE
        }
    }
}
