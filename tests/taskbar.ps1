Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]
$bar = $A::RootElement.FindFirst("Children", (New-Object System.Windows.Automation.PropertyCondition($A::ClassNameProperty, "Shell_TrayWnd")))
$all = $bar.FindAll("Descendants", (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))
@($all | Where-Object { $_.Current.Name -like "*Stand*in*game*" } | ForEach-Object { $_.Current.Name }) -join "|"
