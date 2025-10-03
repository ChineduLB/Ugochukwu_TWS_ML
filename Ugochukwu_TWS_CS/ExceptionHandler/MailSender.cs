using System.Net;
using System.Net.Mail;

namespace Ugochukwu_TWS_CS.MailHandler
{
    public class MailSender
    {
        public static void Email(string htmlString)
        {
            try
            {
                MailMessage message = new MailMessage();
                SmtpClient smtp = new SmtpClient();
                message.From = new MailAddress("chinedu2@hotmail.com");
                message.To.Add(new MailAddress("chinedu2@hotmail.com"));
                message.Subject = "Message From Ugo-Chukwu";
                message.IsBodyHtml = true; //to make message body as html  
                message.Body = htmlString;
                smtp.Port = 587;
                smtp.Host = "smtp.live.com"; //for gmail host  
                smtp.EnableSsl = true;
                smtp.UseDefaultCredentials = false;
                smtp.Credentials = new NetworkCredential("chinedu2@hotmail.com", "******");
                smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                smtp.Send(message);
            }
            catch (Exception) { }
        }
    }
}
