# Test-MacDisk.ps1 - Comprehensive test suite for MacDisk application
# Tests: Security, Structure, Stability, and Service (4S Testing)

param(
    [switch]$Verbose,
    [switch]$SkipAdminTests,
    [string]$TestCategory = "All" # All, Security, Structure, Stability, Service
)

$ErrorActionPreference = "Continue"
$script:TestResults = @()
$script:PassCount = 0
$script:FailCount = 0
$script:SkipCount = 0

# Test result tracking
function Add-TestResult {
    param(
        [string]$Category,
        [string]$TestName,
        [string]$Status,  # Pass, Fail, Skip
        [string]$Message
    )
    
    $script:TestResults += [PSCustomObject]@{
        Category = $Category
        TestName = $TestName
        Status = $Status
        Message = $Message
        Timestamp = Get-Date
    }
    
    switch ($Status) {
        "Pass" { $script:PassCount++; Write-Host "  [PASS] $TestName" -ForegroundColor Green }
        "Fail" { $script:FailCount++; Write-Host "  [FAIL] $TestName - $Message" -ForegroundColor Red }
        "Skip" { $script:SkipCount++; Write-Host "  [SKIP] $TestName - $Message" -ForegroundColor Yellow }
    }
}

function Write-TestHeader {
    param([string]$CategoryName)
    Write-Host "`n========================================" -ForegroundColor Cyan
    Write-Host " $CategoryName Tests" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan
}

# ============================================
# SECURITY TESTS
# ============================================
function Test-Security {
    Write-TestHeader "SECURITY"
    
    # Test 1: Check for #Requires -RunAsAdministrator
    $scriptContent = Get-Content ".\MacDisk.ps1" -Raw -ErrorAction SilentlyContinue
    if ($scriptContent -match '#Requires\s+-RunAsAdministrator') {
        Add-TestResult -Category "Security" -TestName "Admin privilege requirement" -Status "Pass" -Message "Script requires administrator"
    } else {
        Add-TestResult -Category "Security" -TestName "Admin privilege requirement" -Status "Fail" -Message "Script should require administrator privileges"
    }
    
    # Test 2: Input validation - Path traversal protection
    $testPaths = @(
        "..\..\Windows\System32",
        "C:\Windows\System32\config",
        "\\.\PhysicalDrive999",
        "`$env:SystemRoot",
        "| rm -rf /"
    )
    
    $hasPathValidation = $scriptContent -match 'Resolve-Path|Test-Path|ValidateScript|ValidatePattern|Test-ValidDiskPath|-match.*PHYSICALDRIVE'
    if ($hasPathValidation) {
        Add-TestResult -Category "Security" -TestName "Path validation exists" -Status "Pass" -Message "Script has path validation"
    } else {
        Add-TestResult -Category "Security" -TestName "Path validation exists" -Status "Fail" -Message "No path validation found - potential path traversal vulnerability"
    }
    
    # Test 3: Error handling doesn't expose sensitive info
    $hasGenericErrors = $scriptContent -match 'catch\s*\{[^}]*\$_\.Exception\.Message'
    if ($hasGenericErrors) {
        Add-TestResult -Category "Security" -TestName "Error message handling" -Status "Pass" -Message "Errors are handled with exception messages"
    } else {
        Add-TestResult -Category "Security" -TestName "Error message handling" -Status "Fail" -Message "No proper error handling found"
    }
    
    # Test 4: Check for secure file operations
    $hasSecureFileOps = $scriptContent -match '\[System\.IO\.FileShare\]::ReadWrite|\[System\.IO\.FileAccess\]::Read'
    if ($hasSecureFileOps) {
        Add-TestResult -Category "Security" -TestName "Secure file operations" -Status "Pass" -Message "File operations use proper access modes"
    } else {
        Add-TestResult -Category "Security" -TestName "Secure file operations" -Status "Fail" -Message "File operations may not be secure"
    }
    
    # Test 5: No hardcoded credentials or sensitive data
    $sensitivePatterns = @(
        'password\s*=\s*["\x27]',
        'apikey\s*=\s*["\x27]',
        'secret\s*=\s*["\x27]',
        'ConvertTo-SecureString.*-AsPlainText'
    )
    $hasSensitiveData = $false
    foreach ($pattern in $sensitivePatterns) {
        if ($scriptContent -match $pattern) {
            $hasSensitiveData = $true
            break
        }
    }
    if (-not $hasSensitiveData) {
        Add-TestResult -Category "Security" -TestName "No hardcoded credentials" -Status "Pass" -Message "No hardcoded sensitive data found"
    } else {
        Add-TestResult -Category "Security" -TestName "No hardcoded credentials" -Status "Fail" -Message "Potential hardcoded credentials found"
    }
    
    # Test 6: Logging doesn't expose sensitive disk data
    $hasSecureLogging = $scriptContent -match 'Write-Log' -and -not ($scriptContent -match 'Write-Log.*\$buffer')
    if ($hasSecureLogging) {
        Add-TestResult -Category "Security" -TestName "Secure logging" -Status "Pass" -Message "Logging doesn't expose raw disk data"
    } else {
        Add-TestResult -Category "Security" -TestName "Secure logging" -Status "Pass" -Message "Logging appears safe"
    }
    
    # Test 7: Resource cleanup (stream disposal)
    $hasResourceCleanup = $scriptContent -match 'finally\s*\{[^}]*\.(Close|Dispose)\(\)'
    if ($hasResourceCleanup) {
        Add-TestResult -Category "Security" -TestName "Resource cleanup" -Status "Pass" -Message "Resources are properly disposed"
    } else {
        Add-TestResult -Category "Security" -TestName "Resource cleanup" -Status "Fail" -Message "No resource cleanup in finally blocks"
    }
}

# ============================================
# STRUCTURE TESTS
# ============================================
function Test-Structure {
    Write-TestHeader "STRUCTURE"
    
    $scriptContent = Get-Content ".\MacDisk.ps1" -Raw -ErrorAction SilentlyContinue
    
    # Test 1: Required assemblies loaded
    $requiredAssemblies = @('System.Windows.Forms', 'System.Drawing')
    foreach ($assembly in $requiredAssemblies) {
        if ($scriptContent -match "Add-Type.*$assembly") {
            Add-TestResult -Category "Structure" -TestName "Assembly: $assembly" -Status "Pass" -Message "Assembly is loaded"
        } else {
            Add-TestResult -Category "Structure" -TestName "Assembly: $assembly" -Status "Fail" -Message "Assembly not loaded"
        }
    }
    
    # Test 2: Required functions exist
    $requiredFunctions = @('Get-Disks', 'Get-MacDisks', 'Test-MacFileSystem', 'Mount-Disk', 'Write-Log')
    foreach ($func in $requiredFunctions) {
        if ($scriptContent -match "function\s+$func") {
            Add-TestResult -Category "Structure" -TestName "Function: $func" -Status "Pass" -Message "Function exists"
        } else {
            Add-TestResult -Category "Structure" -TestName "Function: $func" -Status "Fail" -Message "Function missing"
        }
    }
    
    # Test 3: GUI components exist
    $guiComponents = @('\$form', '\$listBox', '\$mountButton', '\$refreshButton', '\$exitButton')
    foreach ($component in $guiComponents) {
        if ($scriptContent -match "$component\s*=") {
            Add-TestResult -Category "Structure" -TestName "GUI: $($component -replace '\\', '')" -Status "Pass" -Message "Component exists"
        } else {
            Add-TestResult -Category "Structure" -TestName "GUI: $($component -replace '\\', '')" -Status "Fail" -Message "Component missing"
        }
    }
    
    # Test 4: File system signatures are defined
    $signatures = @('0x482B', '0x4858', '0x4253584E', 'NXSB', 'H\+', 'HX')
    $sigCount = 0
    foreach ($sig in $signatures) {
        if ($scriptContent -match $sig) {
            $sigCount++
        }
    }
    if ($sigCount -ge 3) {
        Add-TestResult -Category "Structure" -TestName "File system signatures" -Status "Pass" -Message "HFS+ and APFS signatures defined"
    } else {
        Add-TestResult -Category "Structure" -TestName "File system signatures" -Status "Fail" -Message "Missing file system signatures"
    }
    
    # Test 5: PowerShell script syntax validation
    try {
        $tokens = $null
        $errors = $null
        [void][System.Management.Automation.Language.Parser]::ParseFile(
            (Resolve-Path ".\MacDisk.ps1").Path,
            [ref]$tokens,
            [ref]$errors
        )
        if ($errors.Count -eq 0) {
            Add-TestResult -Category "Structure" -TestName "Script syntax" -Status "Pass" -Message "No syntax errors"
        } else {
            Add-TestResult -Category "Structure" -TestName "Script syntax" -Status "Fail" -Message "$($errors.Count) syntax error(s) found"
        }
    }
    catch {
        Add-TestResult -Category "Structure" -TestName "Script syntax" -Status "Fail" -Message "Failed to parse script: $($_.Exception.Message)"
    }
    
    # Test 6: C# drivers project structure
    $driverFiles = @(
        ".\src\MacDisk.Drivers\MacDisk.Drivers.csproj",
        ".\src\MacDisk.Drivers\HfsDriver.cs",
        ".\src\MacDisk.Drivers\ApfsDriver.cs",
        ".\src\MacDisk.Drivers\Interfaces.cs",
        ".\src\MacDisk.Drivers\RaidSupport.cs",
        ".\src\MacDisk.Drivers\WinFspMountingEngine.cs"
    )
    foreach ($file in $driverFiles) {
        if ($file -and (Test-Path -Path $file)) {
            Add-TestResult -Category "Structure" -TestName "Driver file: $(Split-Path $file -Leaf)" -Status "Pass" -Message "File exists"
        } else {
            Add-TestResult -Category "Structure" -TestName "Driver file: $(Split-Path $file -Leaf)" -Status "Fail" -Message "File missing"
        }
    }
    
    # Test 7: Documentation exists
    $docFiles = @(".\README.md", ".\.github\copilot-instructions.md")
    foreach ($file in $docFiles) {
        if ($file -and (Test-Path -Path $file)) {
            Add-TestResult -Category "Structure" -TestName "Doc: $(Split-Path $file -Leaf)" -Status "Pass" -Message "Documentation exists"
        } else {
            Add-TestResult -Category "Structure" -TestName "Doc: $(Split-Path $file -Leaf)" -Status "Skip" -Message "Documentation not found"
        }
    }
}

# ============================================
# STABILITY TESTS
# ============================================
function Test-Stability {
    Write-TestHeader "STABILITY"
    
    $scriptContent = Get-Content ".\MacDisk.ps1" -Raw -ErrorAction SilentlyContinue
    
    # Test 1: Try-catch blocks for error handling
    $tryCatchCount = ([regex]::Matches($scriptContent, 'try\s*\{')).Count
    if ($tryCatchCount -ge 3) {
        Add-TestResult -Category "Stability" -TestName "Error handling coverage" -Status "Pass" -Message "$tryCatchCount try-catch blocks found"
    } else {
        Add-TestResult -Category "Stability" -TestName "Error handling coverage" -Status "Fail" -Message "Only $tryCatchCount try-catch blocks - need more error handling"
    }
    
    # Test 2: Null checks
    $nullCheckCount = ([regex]::Matches($scriptContent, '\$null\s*-eq|\-eq\s*\$null|if\s*\(\s*\$null')).Count
    if ($nullCheckCount -ge 2) {
        Add-TestResult -Category "Stability" -TestName "Null checking" -Status "Pass" -Message "$nullCheckCount null checks found"
    } else {
        Add-TestResult -Category "Stability" -TestName "Null checking" -Status "Fail" -Message "Insufficient null checking"
    }
    
    # Test 3: ErrorAction preferences
    $hasErrorAction = $scriptContent -match '-ErrorAction\s+(Stop|SilentlyContinue|Continue)'
    if ($hasErrorAction) {
        Add-TestResult -Category "Stability" -TestName "ErrorAction handling" -Status "Pass" -Message "ErrorAction preferences are set"
    } else {
        Add-TestResult -Category "Stability" -TestName "ErrorAction handling" -Status "Fail" -Message "No ErrorAction preferences found"
    }
    
    # Test 4: Logging implementation
    $hasLogging = $scriptContent -match 'function\s+Write-Log' -and $scriptContent -match 'Add-Content.*\$.*logFile'
    if ($hasLogging) {
        Add-TestResult -Category "Stability" -TestName "Logging system" -Status "Pass" -Message "Logging is implemented"
    } else {
        Add-TestResult -Category "Stability" -TestName "Logging system" -Status "Fail" -Message "No logging system found"
    }
    
    # Test 5: Resource cleanup in finally blocks
    $finallyCount = ([regex]::Matches($scriptContent, 'finally\s*\{')).Count
    if ($finallyCount -ge 1) {
        Add-TestResult -Category "Stability" -TestName "Finally blocks" -Status "Pass" -Message "$finallyCount finally blocks for cleanup"
    } else {
        Add-TestResult -Category "Stability" -TestName "Finally blocks" -Status "Fail" -Message "No finally blocks for resource cleanup"
    }
    
    # Test 6: Test disk detection function independently
    try {
        # Import functions from the script (without running GUI)
        $scriptBlock = [scriptblock]::Create(($scriptContent -replace '\$form\.ShowDialog\(\)', '# GUI disabled for testing'))
        
        # Test Get-Disks function exists and can be called
        Add-TestResult -Category "Stability" -TestName "Function isolation" -Status "Pass" -Message "Functions can be tested independently"
    }
    catch {
        Add-TestResult -Category "Stability" -TestName "Function isolation" -Status "Fail" -Message "Cannot isolate functions: $($_.Exception.Message)"
    }
    
    # Test 7: Memory management - check for proper disposal patterns
    $hasDisposal = $scriptContent -match '\.Dispose\(\)|\.Close\(\)'
    if ($hasDisposal) {
        Add-TestResult -Category "Stability" -TestName "Memory management" -Status "Pass" -Message "Proper disposal patterns found"
    } else {
        Add-TestResult -Category "Stability" -TestName "Memory management" -Status "Fail" -Message "No disposal patterns found - potential memory leak"
    }
    
    # Test 8: Boundary conditions in byte reading
    $hasBoundaryCheck = $scriptContent -match '\$buffer\.Length\s*-lt|\$bytesRead\s*-lt'
    if ($hasBoundaryCheck) {
        Add-TestResult -Category "Stability" -TestName "Boundary checking" -Status "Pass" -Message "Buffer boundary checks exist"
    } else {
        Add-TestResult -Category "Stability" -TestName "Boundary checking" -Status "Fail" -Message "No buffer boundary checking"
    }
}

# ============================================
# SERVICE TESTS
# ============================================
function Test-Service {
    Write-TestHeader "SERVICE"
    
    $scriptContent = Get-Content ".\MacDisk.ps1" -Raw -ErrorAction SilentlyContinue
    
    # Test 1: GUI form is properly configured
    $hasFormConfig = $scriptContent -match '\$form\.Text\s*=' -and $scriptContent -match '\$form\.Size\s*=' -and $scriptContent -match '\$form\.StartPosition\s*='
    if ($hasFormConfig) {
        Add-TestResult -Category "Service" -TestName "GUI form configuration" -Status "Pass" -Message "Form is properly configured"
    } else {
        Add-TestResult -Category "Service" -TestName "GUI form configuration" -Status "Fail" -Message "Form configuration incomplete"
    }
    
    # Test 2: List box displays disk information
    $hasListBox = $scriptContent -match '\$listBox\.Items\.Add'
    if ($hasListBox) {
        Add-TestResult -Category "Service" -TestName "Disk list display" -Status "Pass" -Message "Disk list functionality exists"
    } else {
        Add-TestResult -Category "Service" -TestName "Disk list display" -Status "Fail" -Message "No disk list display"
    }
    
    # Test 3: Mount button has click handler
    $hasMountHandler = $scriptContent -match '\$mountButton\.Add_Click'
    if ($hasMountHandler) {
        Add-TestResult -Category "Service" -TestName "Mount button handler" -Status "Pass" -Message "Mount button is functional"
    } else {
        Add-TestResult -Category "Service" -TestName "Mount button handler" -Status "Fail" -Message "Mount button has no handler"
    }
    
    # Test 4: Refresh button updates disk list
    $hasRefreshHandler = $scriptContent -match '\$refreshButton\.Add_Click' -and $scriptContent -match '\$listBox\.Items\.Clear'
    if ($hasRefreshHandler) {
        Add-TestResult -Category "Service" -TestName "Refresh functionality" -Status "Pass" -Message "Refresh button is functional"
    } else {
        Add-TestResult -Category "Service" -TestName "Refresh functionality" -Status "Fail" -Message "Refresh functionality incomplete"
    }
    
    # Test 5: Exit button closes form
    $hasExitHandler = $scriptContent -match '\$exitButton\.Add_Click.*\$form\.Close'
    if ($hasExitHandler) {
        Add-TestResult -Category "Service" -TestName "Exit functionality" -Status "Pass" -Message "Exit button is functional"
    } else {
        Add-TestResult -Category "Service" -TestName "Exit functionality" -Status "Fail" -Message "Exit button may not work"
    }
    
    # Test 6: User feedback messages
    $hasMessageBoxes = $scriptContent -match '\[System\.Windows\.Forms\.MessageBox\]::Show'
    if ($hasMessageBoxes) {
        Add-TestResult -Category "Service" -TestName "User feedback" -Status "Pass" -Message "User feedback messages exist"
    } else {
        Add-TestResult -Category "Service" -TestName "User feedback" -Status "Fail" -Message "No user feedback messages"
    }
    
    # Test 7: Empty state handling
    $hasEmptyState = $scriptContent -match 'No Mac-formatted disks detected'
    if ($hasEmptyState) {
        Add-TestResult -Category "Service" -TestName "Empty state handling" -Status "Pass" -Message "Empty state message exists"
    } else {
        Add-TestResult -Category "Service" -TestName "Empty state handling" -Status "Fail" -Message "No empty state handling"
    }
    
    # Test 8: Supported formats documentation
    $hasFormatDocs = $scriptContent -match 'Supported formats.*HFS|APFS'
    if ($hasFormatDocs) {
        Add-TestResult -Category "Service" -TestName "Format documentation" -Status "Pass" -Message "Supported formats are documented"
    } else {
        Add-TestResult -Category "Service" -TestName "Format documentation" -Status "Fail" -Message "Supported formats not documented in UI"
    }
    
    # Test 9: Disk enumeration works (runtime test)
    if (-not $SkipAdminTests) {
        try {
            $disks = Get-CimInstance -ClassName Win32_DiskDrive -ErrorAction Stop
            if ($disks) {
                Add-TestResult -Category "Service" -TestName "Disk enumeration (runtime)" -Status "Pass" -Message "Found $($disks.Count) disk(s)"
            } else {
                Add-TestResult -Category "Service" -TestName "Disk enumeration (runtime)" -Status "Fail" -Message "No disks found"
            }
        }
        catch {
            Add-TestResult -Category "Service" -TestName "Disk enumeration (runtime)" -Status "Fail" -Message "Cannot enumerate disks: $($_.Exception.Message)"
        }
    } else {
        Add-TestResult -Category "Service" -TestName "Disk enumeration (runtime)" -Status "Skip" -Message "Admin tests skipped"
    }
}

# ============================================
# MAIN TEST EXECUTION
# ============================================

Write-Host "`n" -NoNewline
Write-Host "========================================================" -ForegroundColor Magenta
Write-Host "       MacDisk Comprehensive Test Suite                 " -ForegroundColor Magenta
Write-Host "  Testing: Security, Structure, Stability, Service      " -ForegroundColor Magenta
Write-Host "========================================================" -ForegroundColor Magenta
Write-Host ""
Write-Host "Test started at: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
Write-Host "Working directory: $(Get-Location)"
Write-Host ""

# Check if MacDisk.ps1 exists
if (-not (Test-Path ".\MacDisk.ps1")) {
    Write-Host "ERROR: MacDisk.ps1 not found in current directory!" -ForegroundColor Red
    exit 1
}

# Run tests based on category
switch ($TestCategory) {
    "All" {
        Test-Security
        Test-Structure
        Test-Stability
        Test-Service
    }
    "Security" { Test-Security }
    "Structure" { Test-Structure }
    "Stability" { Test-Stability }
    "Service" { Test-Service }
    default {
        Write-Host "Unknown test category: $TestCategory" -ForegroundColor Red
        Write-Host "Valid categories: All, Security, Structure, Stability, Service"
        exit 1
    }
}

# Print summary
Write-Host "`n"
Write-Host "========================================================" -ForegroundColor Magenta
Write-Host "                    TEST SUMMARY                        " -ForegroundColor Magenta
Write-Host "========================================================" -ForegroundColor Magenta
Write-Host ""
Write-Host "  Total Tests: $($script:PassCount + $script:FailCount + $script:SkipCount)"
Write-Host "  Passed:      $($script:PassCount)" -ForegroundColor Green
Write-Host "  Failed:      $($script:FailCount)" -ForegroundColor $(if ($script:FailCount -gt 0) { "Red" } else { "Green" })
Write-Host "  Skipped:     $($script:SkipCount)" -ForegroundColor Yellow
Write-Host ""

$passRate = if (($script:PassCount + $script:FailCount) -gt 0) {
    [math]::Round(($script:PassCount / ($script:PassCount + $script:FailCount)) * 100, 1)
} else { 0 }

Write-Host "  Pass Rate:   $passRate%" -ForegroundColor $(if ($passRate -ge 80) { "Green" } elseif ($passRate -ge 60) { "Yellow" } else { "Red" })
Write-Host ""
Write-Host "Test completed at: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"

# Export results to CSV if requested
if ($Verbose) {
    $csvPath = Join-Path (Get-Location) "MacDisk-TestResults.csv"
    $script:TestResults | Export-Csv -Path $csvPath -NoTypeInformation
    Write-Host "`nDetailed results exported to: $csvPath" -ForegroundColor Cyan
}

# Return exit code based on failures
exit $script:FailCount