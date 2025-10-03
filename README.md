Trading With NgRok/TWS/IBKR BOT Setup Steps:										
Synopsis: 										
Send Alerts to Ugochukwu_TWS_CS App from TradingView via Ngrok										
Then send trade orders from  Ugochukwu_TWS_CS App to IBKR via TWS API										

Setup Steps
Step 1										
Switch From Live to Paper Trading										
1. Launch Visual Studio and open Project: Ugochkwu TWS ==>  D:\SoftDev\IBKR\Ugochukwu_TWS_CS\Ugochukwu_TWS_CS										
2. In IbkrApi.cs -- Change Port:  7496 for Live,   7498 for Paper										
Code Snipted in file ==>  IBClient.ClientSocket.eConnect("127.0.0.1", 7498, 0);										
File Location ==> In  D:\SoftDev\IBKR\Ugochukwu_TWS_CS\Ugochukwu_TWS_CS\ibkr\IbkrApi.cs, Line 45 from Paper to Live										
										
Step 2										
1.  Launch Live or Paper TWS  IBKR Trading App										
2. navigate to the TWS' API settings at Edit -> Global Configuration -> API -> Settings										
   Change port on TWS App to match Paper of Live port setting in Ugowhukwu code										
										
Step 3										
Start Ugochukwu_TWS_CS WebService ==>  D:\SoftDev\IBKR\Ugochukwu_TWS_CS\Ugochukwu_TWS_CS										
										
Step 4										
Start NgRok:										
Startup script path ==>  C:\Users\LB\OneDrive\TradingApps\start_ngrok_stable.cmd										
	Backup Script Path ==>  D:\SoftDev\ngrok-stable-windows-amd64									
NgRok Listenint Url ==>  http://chinedu.okoli.ngrok.io										
Trading View Alerts will be sent to the NgRok Listening Url										
										
Step 5										
Send Trading Alerts from Tradingview  - ( Insomnia  for local tests) - 										
										
										
![image](https://github.com/user-attachments/assets/edc3322a-e7f8-4d38-95fe-864148806105)
